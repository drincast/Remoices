using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using RemoteDevices.Agent.Core;
using RemoteDevices.Link.Identity;
using RemoteDevices.Link.Pairing;
using RemoteDevices.Pc;

namespace RemoteDevices.Agent.Tests;

/// <summary>Un agente de verdad escuchando en este PC, y visores que se conectan a él por la red local.</summary>
internal sealed class AgentFixture : IDisposable
{
    private readonly TempFolder _folder = new();

    public AgentFixture(params AgentFeatureFactory[] features)
    {
        Peers = new PeerStore(_folder.File("agent-peers.json"));
        History = new ConnectionHistory(_folder.File("history.jsonl"), TimeProvider.System);
        Options = new AgentHostOptions
        {
            Name = "Agente",
            Identity = Identity,
            Peers = Peers,
            History = History,
            Pairing = Pairing,
            Notice = Notice,
            Log = NullLogger.Instance,
            Features = features,
            Port = 0,
        };
        Host = new AgentHost(Options);
        Host.Start();
        Address = new PcAddress(IPAddress.Loopback.ToString(), Host.Port);
        Viewer = NewViewer("Visor");
    }

    public MachineIdentity Identity { get; } = MachineIdentity.Create();

    public PeerStore Peers { get; }

    public ConnectionHistory History { get; }

    public PairingWindow Pairing { get; } = new(TimeProvider.System);

    public StubNotice Notice { get; } = new();

    public AgentHostOptions Options { get; }

    public AgentHost Host { get; }

    public PcAddress Address { get; }

    public PcConnector Viewer { get; }

    public static async Task EventuallyAsync(Func<bool> condition)
    {
        for (int turn = 0; turn < 200 && !condition(); turn++)
        {
            await Task.Delay(25);
        }

        Assert.True(condition());
    }

    public PcConnector NewViewer(string name, MachineIdentity? identity = null) => new(
        () => identity ??= MachineIdentity.Create(), new PeerStore(_folder.File($"{Guid.NewGuid():N}.json")), name, TimeProvider.System);

    public Task<TrustedPeer> PairAsync(PcConnector? viewer = null)
    {
        Pairing.Open();
        return (viewer ?? Viewer).PairAsync(Address, Pairing.Current!.Code, CancellationToken.None);
    }

    /// <param name="viewer">Quien se conecta.</param>
    /// <param name="listen">Apunta los avisos que interesan antes de empezar a recibir.</param>
    public async Task<PcConnection> ConnectAsync(PcConnector? viewer = null, Action<PcConnection>? listen = null)
    {
        TrustedPeer peer = await PairAsync(viewer);
        PcConnection connection = await (viewer ?? Viewer).ConnectAsync(peer, CancellationToken.None);
        listen?.Invoke(connection);
        connection.Start();
        return connection;
    }

    public IEnumerable<HistoryEvent> Events() => History.Latest(100).Select(e => e.Event).Reverse();

    public void Dispose()
    {
        Host.Dispose();
        _folder.Dispose();
    }

    internal sealed class StubNotice : IConnectionNotice
    {
        public bool CanShow { get; set; } = true;

        public string? Showing { get; private set; }

        public bool Show(string peerName)
        {
            Showing = CanShow ? peerName : null;
            return CanShow;
        }

        public void Hide() => Showing = null;
    }
}
