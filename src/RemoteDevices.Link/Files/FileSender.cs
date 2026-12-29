using System.Threading.Channels;
using RemoteDevices.Link.Messages;
using RemoteDevices.Link.Messages.Files;
using RemoteDevices.Link.Transport;

namespace RemoteDevices.Link.Files;

/// <summary>
/// Manda archivos al otro PC. De uno en uno: hay que esperar a que termine antes de mandar el siguiente. Va detrás de todo
/// lo demás, y nunca tiene en camino más de lo que el otro alcanza a guardar: así el ratón y la imagen no esperan.
/// </summary>
public sealed class FileSender
{
    private readonly LinkSession _session;
    private readonly Lock _gate = new();
    private Sending? _current;
    private int _last;

    public FileSender(LinkSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        _session = session;
        session.Ended.ContinueWith(
            ended =>
            {
                lock (_gate)
                {
                    _current?.End(ended.Result);
                }
            },
            TaskScheduler.Default);
    }

    /// <param name="name">Sin carpeta.</param>
    /// <param name="content">Se lee desde donde esté.</param>
    /// <param name="size">Lo que se va a mandar, aunque después crezca.</param>
    /// <param name="progress">Lo que el otro PC ya guardó.</param>
    /// <param name="cancellation">Lo abandona, y allí no queda nada.</param>
    /// <returns>El nombre con el que quedó allí.</returns>
    /// <exception cref="FileRefusedException">El otro PC no lo quiso.</exception>
    /// <exception cref="LinkException">Se cortó la conexión.</exception>
    /// <exception cref="IOException">No se pudo leer.</exception>
    public async Task<string> SendAsync(string name, Stream content, long size, IProgress<long>? progress, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(content);
        Sending sending;
        lock (_gate)
        {
            if (_current is not null)
            {
                throw new InvalidOperationException("Ya se está mandando otro archivo.");
            }

            _current = sending = new Sending(++_last, size);
        }

        try
        {
            if (_session.Ended.IsCompleted)
            {
                sending.End(await _session.Ended.ConfigureAwait(false));
            }

            _session.Post(MessageType.FileOffer, new FileOffer(sending.Id, SafeFileName.Clean(name), size).Write());
            await PushAsync(sending, content, size, progress, cancellation).ConfigureAwait(false);
            return await sending.Saved.WaitAsync(cancellation).ConfigureAwait(false);
        }
        catch (Exception error) when (error is not (FileRefusedException or LinkException))
        {
            _session.Post(MessageType.FileCancel, new FileCancel(sending.Id).Write());
            throw;
        }
        finally
        {
            lock (_gate)
            {
                _current = null;
            }
        }
    }

    /// <summary>Atiende lo que contesta quien recibe. Falso si el mensaje no es de esto.</summary>
    public bool Handle(Message message)
    {
        switch (message.Type)
        {
            case MessageType.FileReceived:
                var received = FileReceived.Read(message);
                Find(received.Id)?.Advance(received.Bytes);
                return true;
            case MessageType.FileSaved:
                var saved = FileSaved.Read(message);
                Find(saved.Id)?.Finish(SafeFileName.Clean(saved.Name));
                return true;
            case MessageType.FileRefuse:
                var refuse = FileRefuse.Read(message);
                Find(refuse.Id)?.End(new FileRefusedException(refuse.Problem));
                return true;
            default:
                return false;
        }
    }

    private async Task PushAsync(Sending sending, Stream content, long size, IProgress<long>? progress, CancellationToken cancellation)
    {
        long stored = await sending.NextAsync(cancellation).ConfigureAwait(false); // lo acepta
        long sent = 0;
        while (sent < size)
        {
            while (sent - stored > FileChunk.Window - FileChunk.MaximumBytes)
            {
                stored = await sending.NextAsync(cancellation).ConfigureAwait(false);
                progress?.Report(stored);
            }

            // Uno nuevo cada vez: el anterior puede seguir en la fila de salida si se cancela.
            byte[] block = new byte[Math.Min(FileChunk.MaximumBytes, size - sent)];
            Task<int> reading = content.ReadAtLeastAsync(block, block.Length, throwOnEndOfStream: false, cancellation).AsTask();
            if (!reading.IsCompleted && await Task.WhenAny(reading, sending.Saved).ConfigureAwait(false) == sending.Saved)
            {
                // Un disco que no contesta no puede dejar esto esperando después de que el otro lado terminó.
                await sending.Saved.ConfigureAwait(false);
            }

            int read = await reading.ConfigureAwait(false);
            if (read < block.Length)
            {
                throw new EndOfStreamException("El archivo cambió mientras se enviaba.");
            }

            await _session.SendAsync(MessageType.FileChunk, FileChunk.Header(sending.Id), block, SendPriority.Bulk)
                .WaitAsync(cancellation).ConfigureAwait(false);
            sent += read;
        }

        while (stored < size)
        {
            stored = await sending.NextAsync(cancellation).ConfigureAwait(false);
            progress?.Report(stored);
        }
    }

    /// <summary>El otro puede contestar algo de uno que ya se abandonó.</summary>
    private Sending? Find(int id)
    {
        lock (_gate)
        {
            return id > _last ? throw PayloadReader.Malformed() : _current is { } current && current.Id == id ? current : null;
        }
    }

    private sealed class Sending(int id, long size)
    {
        // Solo importa lo último que dijo.
        private readonly Channel<long> _stored = Channel.CreateBounded<long>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropOldest });
        private readonly TaskCompletionSource<string> _saved = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private long _highest = -1;

        public int Id { get; } = id;

        public Task<string> Saved => _saved.Task;

        public void Advance(long bytes)
        {
            if (bytes <= _highest || bytes > size)
            {
                throw PayloadReader.Malformed();
            }

            _highest = bytes;
            _stored.Writer.TryWrite(bytes);
        }

        public void Finish(string name)
        {
            if (_highest != size)
            {
                throw PayloadReader.Malformed();
            }

            _saved.TrySetResult(name);
        }

        public void End(Exception reason)
        {
            _stored.Writer.TryComplete(reason);
            if (_saved.TrySetException(reason))
            {
                _ = _saved.Task.Exception; // puede que nadie llegue a esperarlo
            }
        }

        public async ValueTask<long> NextAsync(CancellationToken cancellation)
        {
            try
            {
                return await _stored.Reader.ReadAsync(cancellation).ConfigureAwait(false);
            }
            catch (ChannelClosedException closed) when (closed.InnerException is { } reason)
            {
                throw reason;
            }
        }
    }
}
