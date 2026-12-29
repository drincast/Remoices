using RemoteDevices.Link.Identity;
using RemoteDevices.Link.Pairing;

namespace RemoteDevices.Agent.Core;

/// <summary>Une la ventana con el resto del agente: traduce lo que pasa a texto y las pulsaciones a acciones.</summary>
public sealed class AgentPresenter : IAgentActions, IDisposable
{
    private const int HistoryShown = 100;

    private static readonly TimeSpan Every = TimeSpan.FromSeconds(1);

    private readonly AgentHostOptions _options;
    private readonly AgentHost _host;
    private readonly IAgentWindow _window;
    private readonly Func<IReadOnlyList<string>> _addresses;
    private readonly Lock _gate = new();
    private readonly ITimer _timer;
    private AgentView? _shown;
    private string _problem;
    private bool _disposed;

    /// <param name="options">Lo mismo que usa <paramref name="host"/>.</param>
    /// <param name="host">Puerta de entrada.</param>
    /// <param name="window">Ventana del sistema.</param>
    /// <param name="addresses">Direcciones de este PC en la red, que pueden cambiar.</param>
    public AgentPresenter(AgentHostOptions options, AgentHost host, IAgentWindow window, Func<IReadOnlyList<string>> addresses)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(host);
        _options = options;
        _host = host;
        _window = window;
        _addresses = addresses;
        _problem = options.Peers.IsDamaged ? AgentText.DamagedPeers : string.Empty;
        host.Changed += Refresh;
        options.Peers.Changed += Refresh;
        options.History.Changed += Refresh;
        options.Pairing.Changed += Refresh;

        // La cuenta atrás del código y las direcciones cambian sin que nadie avise. Sin cambios no se toca la ventana.
        _timer = options.Time.CreateTimer(_ => Refresh(null, EventArgs.Empty), null, TimeSpan.Zero, Every);
    }

    public void TogglePairing()
    {
        if (_options.Pairing.Current is null)
        {
            _problem = string.Empty;
            _options.Pairing.Open();
        }
        else
        {
            _options.Pairing.Close();
        }
    }

    public void Forget(string peerId)
    {
        if (!PeerId.TryParse(peerId, out PeerId id))
        {
            return;
        }

        try
        {
            _host.Revoke(id);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            _problem = $"No se pudo olvidar ese PC: {error.Message}";
            Refresh(null, EventArgs.Empty);
        }
    }

    public void Cut() => _host.Cut();

    public void Dispose()
    {
        _timer.Dispose();
        lock (_gate)
        {
            _disposed = true;
        }

        _host.Changed -= Refresh;
        _options.Peers.Changed -= Refresh;
        _options.History.Changed -= Refresh;
        _options.Pairing.Changed -= Refresh;
    }

    private void Refresh(object? sender, EventArgs e)
    {
        // Se compone fuera del cerrojo: quien avisa puede tener el suyo. Si dos avisos se cruzan, la siguiente vuelta lo arregla.
        AgentView view = Compose();
        lock (_gate)
        {
            if (!_disposed && !view.Equals(_shown))
            {
                _shown = view;
                _window.Update(view);
            }
        }
    }

    private AgentView Compose()
    {
        PairingOffer? offer = _options.Pairing.Current;
        return new AgentView
        {
            Machine = AgentText.Machine(_options.Name, _addresses(), _host.Port),
            Status = _host.ActivePeer is { } peer ? AgentText.Connected(peer) : AgentText.Waiting,
            Code = offer is null ? string.Empty : PairingCode.Display(offer.Code),
            PairingHelp = offer is null ? AgentText.PairingClosed : AgentText.PairingOpen(offer, _options.Time.GetUtcNow()),
            PairingButton = offer is null ? AgentText.ShowCode : AgentText.HideCode,
            Peers = [.. _options.Peers.All.Select(p => new PeerRow(p.Id, AgentText.Peer(p)))],
            History = [.. _options.History.Latest(HistoryShown).Select(AgentText.History)],
            Problem = _problem,
        };
    }
}
