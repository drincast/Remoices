using System.Globalization;

namespace RemoteDevices.Scrcpy;

/// <summary>
/// El programa de scrcpy que corre dentro del móvil. No se instala: se copia a una carpeta temporal,
/// arranca con los permisos de adb y se borra solo al terminar.
/// </summary>
public static class ScrcpyServer
{
    /// <summary>El servidor exige que quien lo arranca indique exactamente su versión.</summary>
    public const string Version = "5.1";

    public const string RemotePath = "/data/local/tmp/scrcpy-server.jar";

    /// <summary>Copia que acompaña a la app.</summary>
    public static string DefaultFile { get; } = Path.Combine(AppContext.BaseDirectory, "native", "scrcpy-server");

    /// <summary>Nombre del socket del móvil para una sesión.</summary>
    internal static string SocketName(int session) =>
        string.Create(CultureInfo.InvariantCulture, $"localabstract:scrcpy_{session:x8}");

    internal static string StartCommand(int session, ScrcpyOptions options) => string.Create(
        CultureInfo.InvariantCulture,
        $"CLASSPATH={RemotePath} app_process / com.genymobile.scrcpy.Server {Version} scid={session:x8} "
        + $"log_level=info tunnel_forward=true audio=false control=true clipboard_autosync=false {options.ToArguments()}");
}
