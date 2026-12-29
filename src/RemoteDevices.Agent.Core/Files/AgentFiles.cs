using Microsoft.Extensions.Logging;
using RemoteDevices.Link.Files;
using RemoteDevices.Link.Identity;
using RemoteDevices.Link.Transport;

namespace RemoteDevices.Agent.Core.Files;

/// <summary>
/// Los archivos que van y vienen con quien esté conectado, y lo que la ventana cuenta de ellos. Lo que manda el visor se guarda
/// sin preguntar, porque ya puede manejar este PC, pero se ve en la ventana y queda en el historial.
/// </summary>
public sealed class AgentFiles(ReceivedFolder folder, PeerStore peers, ConnectionHistory history, ILogger log)
{
    private readonly Lock _gate = new();
    private FileFeature? _active;
    private string _status = string.Empty;

    /// <summary>Cambió <see cref="Status"/>. El avance no avisa: la ventana ya se repasa cada segundo.</summary>
    public event EventHandler? Changed;

    /// <summary>Lo que está pasando o lo último que pasó, en palabras, o nada.</summary>
    public string Status
    {
        get
        {
            lock (_gate)
            {
                return _status;
            }
        }
    }

    internal ReceivedFolder Folder { get; } = folder;

    internal ILogger Log { get; } = log;

    /// <summary>La parte de una conexión.</summary>
    public IAgentFeature Open(LinkSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        string peer = peers.Find(session.Peer)?.Name ?? "Otro PC";
        var feature = new FileFeature(this, session, peer);
        lock (_gate)
        {
            _active = feature;
            _status = string.Empty;
        }

        return feature;
    }

    /// <summary>Le ofrece un archivo a quien está conectado. Si no hay nadie, no hace nada.</summary>
    public void Send(string path)
    {
        FileFeature? active;
        lock (_gate)
        {
            active = _active;
        }

        active?.Send(path);
    }

    internal void Show(string status, bool isProgress = false)
    {
        lock (_gate)
        {
            _status = status;
        }

        if (!isProgress)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    internal void Remember(HistoryEvent what, string peer) => history.Add(what, peer, null);

    internal void Leave(FileFeature feature)
    {
        lock (_gate)
        {
            if (_active == feature)
            {
                _active = null;
            }
        }
    }
}
