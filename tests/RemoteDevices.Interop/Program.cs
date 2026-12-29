using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using RemoteDevices.Agent.Core;
using RemoteDevices.Agent.Core.Input;
using RemoteDevices.Agent.Core.Screen;
using RemoteDevices.Agent.Linux;
using RemoteDevices.Agent.Tests;
using RemoteDevices.Link.Identity;
using RemoteDevices.Link.Pairing;

// El agente de verdad, sin su ventana, para las pruebas del código de Android. Obedece una orden por línea y contesta con una
// línea a cada una. Con --desktop usa la pantalla y el teclado de este PC; si no, unos inventados. Con --viewer es al revés:
// hace de visor y se conecta a un móvil.
string folder = args[0];
if (args.Contains("--viewer"))
{
    await ViewerProgram.RunAsync(folder);
    return;
}

bool desktop = args.Contains("--desktop");
var pairing = new PairingWindow(TimeProvider.System);
var peers = new PeerStore(Path.Combine(folder, "peers.json"));
var screens = new StubScreens();
var input = new StubInput();
IReadOnlyList<AgentFeatureFactory> features = desktop && OperatingSystem.IsLinux()
    ? LinuxDesktop.Features(AgentPaths.In(folder), NullLogger.Instance)
    :
    [
        session => new ScreenFeature(session, screens, NullLogger.Instance),
        session => new InputFeature(session, input, NullLogger.Instance),
    ];
var identity = MachineIdentity.LoadOrCreate(Path.Combine(folder, "identity.key"));
using var host = new AgentHost(new AgentHostOptions
{
    Name = "PC de prueba ñ",
    Identity = identity,
    Peers = peers,
    History = new ConnectionHistory(Path.Combine(folder, "history.jsonl"), TimeProvider.System),
    Pairing = pairing,
    Notice = new SilentNotice(),
    Log = NullLogger.Instance,
    Features = features,
    Port = args.Length > 1 && int.TryParse(args[1], CultureInfo.InvariantCulture, out int port) ? port : 0,
});
host.Start();
Console.WriteLine($"{host.Port} {identity.Id}");

while (Console.ReadLine() is { } line)
{
    string[] words = line.Split(' ');
    Console.WriteLine(words[0] switch
    {
        "code" => NewCode(),
        "attempts" => (pairing.Current?.AttemptsLeft ?? 0).ToString(CultureInfo.InvariantCulture),
        "peers" => string.Join(' ', peers.All.Select(peer => peer.Id)),
        "active" => host.ActivePeer ?? "-",
        "cut" => Do(host.Cut),
        "forget" => Do(() => peers.All.ToList().ForEach(peer => host.Revoke(PeerId.TryParse(peer.Id, out PeerId id) ? id : default))),
        "paint" => Do(() => screens.Paint(uint.Parse(words[1], NumberStyles.HexNumber, CultureInfo.InvariantCulture))),
        "opened" => string.Join(' ', screens.Opened),
        "input" => input.Done,
        _ => "?",
    });
}

string NewCode()
{
    pairing.Open();
    return pairing.Current!.Code;
}

static string Do(Action action)
{
    action();
    return "ok";
}

/// <summary>El aviso de que hay alguien conectado: aquí no hay a quién mostrárselo.</summary>
internal sealed class SilentNotice : IConnectionNotice
{
    public bool Show(string peerName) => true;

    public void Hide()
    {
    }
}
