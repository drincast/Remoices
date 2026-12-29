using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using RemoteDevices.Core.Media;
using RemoteDevices.Link;
using RemoteDevices.Link.Identity;
using RemoteDevices.Link.Messages.Input;
using RemoteDevices.Link.Messages.Screen;
using RemoteDevices.Pc;

/// <summary>
/// El visor de verdad, sin su ventana, conectado a un móvil escrito en Kotlin. Obedece una orden por línea y contesta con una
/// línea a cada una. Lo que recibe del móvil queda en una lista que se pide con "seen".
/// </summary>
internal static class ViewerProgram
{
    private static readonly ConcurrentQueue<string> Seen = new();
    private static PcConnection? _connection;
    private static int _slow;

    public static async Task RunAsync(string folder)
    {
        var identity = MachineIdentity.LoadOrCreate(Path.Combine(folder, "identity.key"));
        var known = new PeerStore(Path.Combine(folder, "peers.json"));
        var connector = new PcConnector(() => identity, known, "Visor de prueba ñ", TimeProvider.System);
        Console.WriteLine($"0 {identity.Id}");
        while (Console.ReadLine() is { } line)
        {
            string[] words = line.Split(' ');
            string answer;
            try
            {
                answer = words[0] switch
                {
                    "pair" => await PairAsync(connector, words[1], words[2]),
                    "connect" => await ConnectAsync(connector),
                    "forget" => Do(() => known.All.ToList().ForEach(peer => known.Forget(PeerId.TryParse(peer.Id, out PeerId id) ? id : default))),
                    "seen" => string.Join('|', Seen),
                    "close" => Do(() => _connection!.Dispose()),
                    "show" => Do(() => _connection!.Screen.Show(new StartScreen("", words[1] == "half", 60))),
                    "slow" => Do(() => _slow = int.Parse(words[1], CultureInfo.InvariantCulture)),
                    "stop" => Do(_connection!.Screen.Stop),
                    "move" => Do(() => _connection!.Input.Move(Number(words[1]), Number(words[2]), HeldKeys.None)),
                    "button" => Do(() => _connection!.Input.Press(
                        Enum.Parse<PointerButton>(words[1]), words[2] == "down", Number(words[3]), Number(words[4]), HeldKeys.None)),
                    "turn" => Do(() => _connection!.Input.Turn(Number(words[1]), Number(words[2]), 0.5, 0.5, HeldKeys.None)),
                    "tap" => Do(() => _connection!.Input.Tap(Enum.Parse<RemoteKey>(words[1]), HeldKeys.None)),
                    "control" => Do(() => _connection!.Input.Press(words[1][0], isDown: true, HeldKeys.Control)),
                    "type" => Do(() => _connection!.Input.Type(line["type ".Length..])),
                    "clipboard" => Do(() => _connection!.Clipboard.Share(true)),
                    _ => "?",
                };
            }
            catch (LinkException error)
            {
                answer = error.Problem.ToString();
            }

            Console.WriteLine(answer);
        }

        _connection?.Dispose();
    }

    private static async Task<string> PairAsync(PcConnector connector, string address, string code)
    {
        _ = PcAddress.TryParse(address, out PcAddress parsed);
        TrustedPeer peer = await connector.PairAsync(parsed, code, CancellationToken.None);
        return $"{peer.Id} {peer.Name}";
    }

    private static async Task<string> ConnectAsync(PcConnector connector)
    {
        Seen.Clear();
        PcConnection connection = await connector.ConnectAsync(connector.Known.All.Single(), CancellationToken.None);
        _connection = connection;
        connection.KindKnown += kind => Seen.Enqueue($"{kind}");
        connection.Screen.ScreensChanged += screens =>
            Seen.Enqueue(string.Join(' ', screens.Select(screen => $"{screen.Name} {screen.Width}x{screen.Height}")));
        connection.Screen.StateChanged += state => Seen.Enqueue($"{state}");
        connection.Input.StateChanged += state => Seen.Enqueue($"Input{state}");
        _ = connection.Ended.ContinueWith(
            ended => Seen.Enqueue($"Ended{ended.Result.Problem}"), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
        _ = Task.Run(() => ReadPicturesAsync(connection));
        connection.Start();
        return connection.Name;
    }

    private static async Task ReadPicturesAsync(PcConnection connection)
    {
        while (await connection.Screen.ReadAsync() is { } packet)
        {
            string hash = Convert.ToHexString(SHA256.HashData(packet.Data.Span))[..8];
            await Task.Delay(_slow);
            Seen.Enqueue($"{(packet.IsKeyFrame ? "Key" : "Delta")} {packet.Data.Length} {hash}");
        }
    }

    private static double Number(string text) => double.Parse(text, CultureInfo.InvariantCulture);

    private static string Do(Action action)
    {
        action();
        return "ok";
    }
}
