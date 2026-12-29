using System.Threading.Channels;
using RemoteDevices.Link.Messages;
using RemoteDevices.Link.Messages.Files;
using RemoteDevices.Link.Transport;

namespace RemoteDevices.Link.Files;

/// <summary>
/// Guarda los archivos que manda el otro PC, de uno en uno. Comprueba que cada trozo sea de un archivo aceptado, que no pase del
/// tamaño que se dijo y que no llegue más deprisa de lo acordado.
/// </summary>
public sealed class FileReceiver(LinkSession session, ReceivedFolder folder, IFileReception reception) : IDisposable
{
    // Windows y Linux: no queda sitio en el disco.
    private static readonly int[] DiskFull = [unchecked((int)0x80070070), unchecked((int)0x80070027), 28];

    private readonly Lock _gate = new();
    private readonly CancellationTokenSource _closing = new();
    private Arriving? _current;
    private int _last;

    /// <summary>Termina cuando ya no se escribe nada, y lo que estuviera a medias se borró.</summary>
    public Task Work { get; private set; } = Task.CompletedTask;

    /// <summary>Atiende lo que manda quien envía. Falso si el mensaje no es de esto.</summary>
    public bool Handle(Message message)
    {
        switch (message.Type)
        {
            case MessageType.FileOffer:
                Begin(FileOffer.Read(message));
                return true;
            case MessageType.FileChunk:
                (int id, ReadOnlyMemory<byte> data) = FileChunk.Read(message);
                Find(id)?.Take(data);
                return true;
            case MessageType.FileCancel:
                if (Find(FileCancel.Read(message).Id) is { } abandoned)
                {
                    // Detrás puede venir ya el siguiente, que espera a que este se termine de borrar.
                    Leave(abandoned);
                    abandoned.Cancel();
                }

                return true;
            default:
                return false;
        }
    }

    /// <summary>Abandona lo que esté llegando.</summary>
    public void Dispose() => _closing.Cancel();

    private void Begin(FileOffer offer)
    {
        lock (_gate)
        {
            if (offer.Id <= _last || _current is not null)
            {
                throw PayloadReader.Malformed();
            }

            _last = offer.Id;
            _current = new Arriving(offer, CancellationTokenSource.CreateLinkedTokenSource(_closing.Token));
            Work = ReceiveAsync(Work, _current);
        }
    }

    private async Task ReceiveAsync(Task previous, Arriving arriving)
    {
        await previous.ConfigureAwait(ConfigureAwaitOptions.ForceYielding | ConfigureAwaitOptions.SuppressThrowing);
        using CancellationTokenSource stop = arriving.Stop;
        FileProblem? problem = null;
        try
        {
            FileOffer offer = arriving.Offer;
            string name = SafeFileName.Clean(offer.Name);
            if (!await reception.AcceptAsync(name, offer.Size, stop.Token).ConfigureAwait(false))
            {
                problem = FileProblem.Declined;
            }
            else if (!folder.HasRoom(offer.Size))
            {
                problem = FileProblem.NoSpace;
            }
            else
            {
                string saved = await StoreAsync(arriving, name, stop.Token).ConfigureAwait(false);
                Leave(arriving);
                session.Post(MessageType.FileSaved, new FileSaved(offer.Id, saved).Write());
                reception.Saved(saved);
                return;
            }
        }
        catch (OperationCanceledException)
        {
            // Quien lo enviaba ya lo sabe, o ya no está.
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            problem = DiskFull.Contains(error.HResult) ? FileProblem.NoSpace : FileProblem.Failed;
        }

        Leave(arriving);
        if (problem is { } reason)
        {
            session.Post(MessageType.FileRefuse, new FileRefuse(arriving.Offer.Id, reason).Write());
        }

        reception.Stopped(problem);
    }

    private async Task<string> StoreAsync(Arriving arriving, string name, CancellationToken stop)
    {
        await using ArrivingFile file = folder.Create(name);
        long stored = 0;
        Tell();
        while (stored < arriving.Offer.Size)
        {
            ReadOnlyMemory<byte> data = await arriving.Blocks.ReadAsync(stop).ConfigureAwait(false);
            await file.Content.WriteAsync(data, stop).ConfigureAwait(false);
            stored += data.Length;
            Tell();
        }

        stop.ThrowIfCancellationRequested();
        return await file.CompleteAsync().ConfigureAwait(false);

        void Tell()
        {
            arriving.Allow(stored);
            session.Post(MessageType.FileReceived, new FileReceived(arriving.Offer.Id, stored).Write());
            reception.Advanced(stored);
        }
    }

    private void Leave(Arriving arriving)
    {
        lock (_gate)
        {
            if (_current == arriving)
            {
                _current = null;
            }
        }
    }

    /// <summary>Después de rechazar uno todavía pueden llegar trozos suyos que ya venían de camino.</summary>
    private Arriving? Find(int id)
    {
        lock (_gate)
        {
            return id > _last ? throw PayloadReader.Malformed() : _current?.Offer.Id == id ? _current : null;
        }
    }

    private sealed class Arriving(FileOffer offer, CancellationTokenSource stop)
    {
        private readonly Channel<ReadOnlyMemory<byte>> _blocks = Channel.CreateUnbounded<ReadOnlyMemory<byte>>();
        private long _taken;
        private long _allowed = -1;

        public FileOffer Offer { get; } = offer;

        public CancellationTokenSource Stop { get; } = stop;

        public ChannelReader<ReadOnlyMemory<byte>> Blocks => _blocks.Reader;

        /// <summary>Ya se guardó hasta ahí, y puede venir otro tanto.</summary>
        public void Allow(long stored) => Volatile.Write(ref _allowed, stored + FileChunk.Window);

        /// <summary>Corre en el hilo que lee la red, así que no toca el disco.</summary>
        public void Take(ReadOnlyMemory<byte> data)
        {
            _taken += data.Length;
            if (_taken > Offer.Size || _taken > Volatile.Read(ref _allowed))
            {
                throw PayloadReader.Malformed();
            }

            _blocks.Writer.TryWrite(data);
        }

        public void Cancel()
        {
            try
            {
                Stop.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // Terminó justo antes.
            }
        }
    }
}
