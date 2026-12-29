using RemoteDevices.Link;
using RemoteDevices.Link.Files;
using RemoteDevices.Link.Messages;
using RemoteDevices.Link.Messages.Files;
using RemoteDevices.Link.Transport;

namespace RemoteDevices.Pc;

/// <summary>Archivos que van al otro PC o vienen de él.</summary>
public sealed class PcFiles : IDisposable
{
    private readonly LinkSession _link;
    private readonly FileSender _sender;
    private FileReceiver? _receiver;

    internal PcFiles(LinkSession link) => (_link, _sender) = (link, new FileSender(link));

    /// <summary>Quién decide y dónde se guarda. Antes de empezar a recibir; sin esto se rechaza todo.</summary>
    public void Receive(ReceivedFolder folder, IFileReception reception) => _receiver = new FileReceiver(_link, folder, reception);

    /// <summary>De uno en uno: hay que esperar a que termine antes de mandar otro.</summary>
    /// <inheritdoc cref="FileSender.SendAsync" />
    public Task<string> SendAsync(string name, Stream content, long size, IProgress<long>? progress, CancellationToken cancellation) =>
        _sender.SendAsync(name, content, size, progress, cancellation);

    /// <summary>Abandona lo que esté llegando.</summary>
    public void Dispose() => _receiver?.Dispose();

    /// <summary>Igual, y termina cuando no queda nada a medias en el disco.</summary>
    public async Task StopReceivingAsync()
    {
        if (_receiver is { } receiver)
        {
            Dispose();
            await receiver.Work.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    internal bool Handle(Message message)
    {
        if (_sender.Handle(message) || _receiver?.Handle(message) == true)
        {
            return true;
        }

        if (message.Type != MessageType.FileOffer)
        {
            return false;
        }

        _link.Post(MessageType.FileRefuse, new FileRefuse(FileOffer.Read(message).Id, FileProblem.Declined).Write());
        return true;
    }
}
