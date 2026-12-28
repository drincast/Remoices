using System.Globalization;
using RemoteDevices.Simulation;

// Móvil simulado para probar la app a mano, sin un Android conectado.
//   server <puerto>  hace de servidor adb: la app lo usa con ANDROID_ADB_SERVER_PORT=<puerto>
//   adbd <puerto>    hace de móvil: "adb connect 127.0.0.1:<puerto>"
// Escribe en la consola cada orden que recibe de la app.
// Con otros tres datos, <video.h264> <ancho> <alto>, muestra ese video en vez de los cuatro colores.
if (args is not [string mode, string portText, .. string[] video] || !int.TryParse(portText, CultureInfo.InvariantCulture, out int port))
{
    Console.Error.WriteLine("Uso: RemoteDevices.Simulation server|adbd <puerto> [<video.h264> <ancho> <alto>]");
    return 1;
}

var phone = new FakePhone("SIMULADO01");
if (video is [string path, string width, string height])
{
    phone.Video.Screen = Recording.Load(
        path, int.Parse(width, CultureInfo.InvariantCulture), int.Parse(height, CultureInfo.InvariantCulture));
}

phone.Received += Console.WriteLine;
phone.Video.Input.Received += order => Console.WriteLine(order);
await using TcpServer server = mode == "server" ? new FakeAdbServer(port) : new FakeAdbd(phone, port);
var nearby = new FakeWireless(new FakePhone("SIMULADO02") { Model = "Inalámbrico 13" });
(server as FakeAdbServer)?.Plug(phone);
(server as FakeAdbServer)?.Announce(nearby);
Console.WriteLine($"Móvil simulado en el puerto {server.Port}. Escribe «r» para girarlo, o «c texto» para copiar algo en él. Ctrl+C para salir.");
if (mode == "server")
{
    Console.WriteLine($"Hay otro para conectar por Wi-Fi: dirección {nearby.PairingAddress}, código {nearby.Code}. Escribe «w» para abrir otra vez su ventana.");
}

var exit = new TaskCompletionSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    exit.TrySetResult();
};
_ = Task.Run(() =>
{
    while (Console.ReadLine() is { } line)
    {
        if (line == "r")
        {
            phone.Video.Rotate();
        }
        else if (line == "w")
        {
            nearby.Code = "123456";
        }
        else if (line.StartsWith("c ", StringComparison.Ordinal))
        {
            phone.Video.Input.Copy(line[2..]);
        }
    }
});
await exit.Task;
return 0;
