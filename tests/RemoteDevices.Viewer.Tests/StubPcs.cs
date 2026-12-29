using RemoteDevices.Link.Identity;
using RemoteDevices.Pc;

namespace RemoteDevices.Viewer.Tests;

/// <summary>Contesta lo que la prueba decida al emparejarse o conectarse con otro PC.</summary>
internal sealed class StubPcs : IPcConnector, IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("rd-pcs");

    public StubPcs() => Known = new PeerStore(Path.Combine(_folder.FullName, "pcs.json"));

    public PeerStore Known { get; }

    public List<string> Calls { get; } = [];

    public Exception? Error { get; set; }

    /// <summary>Si existe, la respuesta espera hasta que termine.</summary>
    public Task Wait { get; set; } = Task.CompletedTask;

    public static TrustedPeer Peer(string name)
    {
        var identity = MachineIdentity.Create();
        return new TrustedPeer(identity.Id.Value, name, "192.0.2.5", DateTimeOffset.UnixEpoch);
    }

    public async Task<TrustedPeer> PairAsync(PcAddress address, string code, CancellationToken cancellation)
    {
        await AnswerAsync($"pair {address} {code}", cancellation);
        TrustedPeer peer = Peer("Portátil") with { Address = address.ToString() };
        Known.Trust(peer);
        return peer;
    }

    public async Task<PcConnection> ConnectAsync(TrustedPeer peer, CancellationToken cancellation)
    {
        await AnswerAsync($"connect {peer.Name}", cancellation);
        throw new InvalidOperationException("Para conectarse de verdad hace falta un agente.");
    }

    public void Dispose() => _folder.Delete(recursive: true);

    private async Task AnswerAsync(string call, CancellationToken cancellation)
    {
        Calls.Add(call);
        await Wait.WaitAsync(cancellation);
        if (Error is not null)
        {
            throw Error;
        }
    }
}
