using System.Globalization;
using RemoteDevices.Simulation;

// Móvil simulado para probar la app a mano, sin un Android conectado.
//   server <puerto>  hace de servidor adb: la app lo usa con ANDROID_ADB_SERVER_PORT=<puerto>
//   adbd <puerto>    hace de móvil: "adb connect 127.0.0.1:<puerto>"
if (args is not [string mode, string portText] || !int.TryParse(portText, CultureInfo.InvariantCulture, out int port))
{
    Console.Error.WriteLine("Uso: RemoteDevices.Simulation server|adbd <puerto>");
    return 1;
}

var phone = new FakePhone("SIMULADO01");
await using TcpServer server = mode == "server" ? new FakeAdbServer(port) : new FakeAdbd(phone, port);
(server as FakeAdbServer)?.Plug(phone);
Console.WriteLine($"Móvil simulado en el puerto {server.Port}. Escribe «r» para girarlo. Ctrl+C para salir.");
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
    }
});
await exit.Task;
return 0;
