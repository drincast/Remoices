using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using RemoteDevices.Link;
using RemoteDevices.Link.Files;
using RemoteDevices.Link.Messages;
using RemoteDevices.Link.Messages.Files;
using RemoteDevices.Link.Transport;

namespace RemoteDevices.Agent.Core.Files;

/// <summary>Los archivos de una conexión. El registro solo dice cuántos bytes, nunca el nombre.</summary>
internal sealed class FileFeature : IAgentFeature, IFileReception
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(2);

    private readonly AgentFiles _files;
    private readonly string _peer;
    private readonly FileSender _sender;
    private readonly FileReceiver _receiver;
    private readonly Channel<string> _outgoing = Channel.CreateUnbounded<string>(new UnboundedChannelOptions { SingleReader = true });
    private readonly CancellationTokenSource _closing = new();
    private readonly Task _sending;
    private (string Name, long Size) _arriving;
    private bool _hasReceived;
    private bool _hasSent;

    public FileFeature(AgentFiles files, LinkSession session, string peer)
    {
        (_files, _peer) = (files, peer);
        _sender = new FileSender(session);
        _receiver = new FileReceiver(session, files.Folder, this);
        _sending = Task.Run(SendAllAsync);
    }

    public bool Handle(Message message) => _receiver.Handle(message) || _sender.Handle(message);

    /// <summary>Si ya se está mandando otro, espera su turno.</summary>
    public void Send(string path) => _outgoing.Writer.TryWrite(path);

    public void Dispose()
    {
        _files.Leave(this);
        _outgoing.Writer.TryComplete();
        _closing.Cancel();
        _receiver.Dispose();

        // Que lo que quedó a medias se borre antes de que el agente se cierre.
        Task.WhenAll(_sending, _receiver.Work).ContinueWith(static _ => { }, TaskScheduler.Default).Wait(Patience);
        _closing.Dispose();
    }

    Task<bool> IFileReception.AcceptAsync(string name, long size, CancellationToken withdrawn)
    {
        _arriving = (name, size);
        if (!_hasReceived)
        {
            // Una línea por conexión: muchos archivos no pueden borrar el resto del historial.
            _hasReceived = true;
            _files.Remember(HistoryEvent.ReceivedFiles, _peer);
        }

        _files.Show(AgentText.Receiving(name, 0, size, _peer));
        return Task.FromResult(true);
    }

    void IFileReception.Advanced(long bytes) => _files.Show(AgentText.Receiving(_arriving.Name, bytes, _arriving.Size, _peer), isProgress: true);

    void IFileReception.Saved(string name)
    {
        _files.Log.LogInformation("Llegó un archivo de {Size} bytes", _arriving.Size);
        _files.Show(AgentText.Received(name, _files.Folder.Path));
    }

    void IFileReception.Stopped(FileProblem? problem)
    {
        _files.Log.LogInformation("Un archivo de {Size} bytes no llegó: {Problem}", _arriving.Size, problem);
        _files.Show(AgentText.NotReceived(_arriving.Name, problem));
    }

    private async Task SendAllAsync()
    {
        try
        {
            await foreach (string path in _outgoing.Reader.ReadAllAsync(_closing.Token).ConfigureAwait(false))
            {
                await SendAsync(path).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Terminó la conexión.
        }
    }

    private async Task SendAsync(string path)
    {
        string name = Path.GetFileName(path);
        try
        {
            await using var content = new FileStream(
                path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, bufferSize: 0, useAsync: true);
            long size = content.Length;
            _files.Show(AgentText.WaitingFor(name, _peer));
            var progress = new Progress(bytes => _files.Show(AgentText.Sending(name, bytes, size, _peer), isProgress: true));
            await _sender.SendAsync(name, content, size, progress, _closing.Token).ConfigureAwait(false);
            _files.Log.LogInformation("Se envió un archivo de {Size} bytes", size);
            _files.Show(AgentText.Sent(name, _peer));
            if (!_hasSent)
            {
                _hasSent = true;
                _files.Remember(HistoryEvent.SentFiles, _peer);
            }
        }
        catch (FileRefusedException refused)
        {
            _files.Show(AgentText.NotSent(name, _peer, refused.Problem));
        }
        catch (Exception error) when (error is LinkException or OperationCanceledException)
        {
            _files.Show(AgentText.NotSent(name, _peer, null));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            // El mensaje del sistema trae la ruta: se queda en la pantalla y no va al registro.
            _files.Log.LogInformation("No se pudo leer un archivo para enviarlo: {Error}", error.GetType().Name);
            _files.Show(AgentText.Unreadable(name));
        }
    }

    /// <summary>El de siempre avisa por otro hilo, y un avance atrasado podría tapar el final.</summary>
    private sealed class Progress(Action<long> report) : IProgress<long>
    {
        public void Report(long value) => report(value);
    }
}
