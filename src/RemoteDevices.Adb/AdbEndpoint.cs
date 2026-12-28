using System.Globalization;

namespace RemoteDevices.Adb;

/// <summary>Dirección del servidor adb. Siempre es este mismo PC; el puerto cambia en las pruebas.</summary>
public sealed record AdbEndpoint(string Host, int Port)
{
    public const int DefaultPort = 5037;

    /// <summary>Respeta ANDROID_ADB_SERVER_PORT, la misma variable que usa adb para cambiar de puerto.</summary>
    public static AdbEndpoint Default { get; } = new("127.0.0.1", ReadPort());

    private static int ReadPort() =>
        int.TryParse(Environment.GetEnvironmentVariable("ANDROID_ADB_SERVER_PORT"), CultureInfo.InvariantCulture, out int port)
            ? port
            : DefaultPort;
}
