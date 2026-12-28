using RemoteDevices.Adb;

namespace RemoteDevices.Viewer.Text;

/// <summary>Todos los textos que ve el usuario, juntos para revisarlos o traducirlos.</summary>
public static class UiText
{
    public const string DevicesTitle = "Dispositivos";
    public const string Searching = "Buscando móviles…";
    public const string NoDevices =
        "No hay móviles conectados.\n\nConecta el móvil por USB y activa la depuración USB en las opciones de desarrollador.";
    public const string AdbFailed = "No se pudo hablar con adb. Se vuelve a intentar cada pocos segundos.";

    public const string AdbSetupTitle = "Falta adb";
    public const string AdbSetupExplanation =
        "adb es la herramienta de Google para hablar con el móvil por USB. La app puede bajarla de la página oficial "
        + "de Google y guardarla solo en su propia carpeta. Al bajarla aceptas los términos de Google.";
    public const string AdbTerms = "Ver los términos de Google";
    public const string AdbInstall = "Bajar adb de Google";
    public const string AdbInstalling = "Bajando adb…";
    public const string AdbUnsupported = "Google no publica adb para este sistema. Instálalo con el gestor de paquetes.";

    public const string LiveStart = "Ver en vivo";
    public const string LiveStop = "Detener";
    public const string LiveStarting = "Conectando… Si tarda, desbloquea el móvil.";

    public const string Capture = "Capturar pantalla";
    public const string Save = "Guardar imagen…";
    public const string Capturing = "Capturando…";
    public const string CaptureHint = "Pulsa «Ver en vivo» para ver la pantalla, o «Capturar pantalla» para guardar una imagen.";
    public const string SaveTitle = "Guardar imagen";
    public const string PngFiles = "Imagen PNG";
    public const string InvalidImage = "El móvil envió una imagen que no se puede abrir.";

    public const string CapturedWhileLive = "Captura lista. Puedes guardarla con «Guardar imagen…».";

    public static string LiveEnded(string? problem) => $"El móvil dejó de enviar la pantalla. {problem}".TrimEnd();

    public static string LiveFailed(string reason) => $"No se pudo ver la pantalla en vivo. {reason}";

    public static string Saved(string path) => $"Guardada en {path}";

    public static string CaptureFailed(string reason) => $"No se pudo capturar la pantalla. {reason}";

    public static string SaveFailed(string reason) => $"No se pudo guardar la imagen. {reason}";

    public static string AdbSource(Uri address) => $"Origen: {address}";

    public static string AdbInstallFailed(string reason) => $"No se pudo bajar adb. {reason}";

    public static string AndroidVersion(string version) => $"Android {version}";

    public static string DeviceState(AdbDeviceState state) => state switch
    {
        AdbDeviceState.Online => "Listo",
        AdbDeviceState.Unauthorized => "Falta tu permiso",
        AdbDeviceState.Offline => "Sin respuesta",
        AdbDeviceState.NoPermissions => "Sin acceso al USB",
        _ => "No disponible",
    };

    public static string DeviceHelp(AdbDeviceState state) => state switch
    {
        AdbDeviceState.Online => string.Empty,
        AdbDeviceState.Unauthorized =>
            "Desbloquea el móvil y acepta el aviso «¿Permitir depuración USB?». Si no aparece, desconecta el cable y vuelve a conectarlo.",
        AdbDeviceState.Offline => "Desconecta el cable, vuelve a conectarlo y desbloquea el móvil.",
        AdbDeviceState.NoPermissions =>
            "Linux no deja usar este USB. En Ubuntu o Debian instala el paquete android-sdk-platform-tools-common y vuelve a conectar el cable.",
        _ => "Reinicia el móvil de forma normal y vuelve a conectarlo.",
    };
}
