using System.Globalization;
using Remoices.Adb;
using Remoices.Adb.Wireless;
using Remoices.Core.Diagnostics;
using Remoices.Link;
using Remoices.Link.Messages.Clipboard;
using Remoices.Link.Messages.Files;
using Remoices.Link.Messages.Input;
using Remoices.Link.Messages.Screen;
using Remoices.Video;
using Remoices.Viewer.ViewModels;

namespace Remoices.Viewer.Text;

/// <summary>Todos los textos que ve el usuario, juntos para revisarlos o traducirlos.</summary>
public static class UiText
{
    public const string DevicesTitle = "Dispositivos";
    public const string Searching = "Buscando móviles…";
    public const string NoDevices =
        "No hay móviles conectados.\n\nConecta el móvil por USB y activa la depuración USB en las opciones de desarrollador.\n\n"
        + "Sin cable, usa «Conectar por Wi-Fi…».";
    public const string AdbFailed = "No se pudo hablar con adb. Se vuelve a intentar cada pocos segundos.";

    public static string SilentEmulators(int count) => $"Emuladores sin respuesta ({count})";

    public static string SilentEmulatorHelp(int port) => $"Puerto {port}. Otro programa puede estar usándolo.";

    public const string AdbSetupTitle = "Falta adb";
    public const string AdbSetupExplanation =
        "adb es la herramienta de Google para hablar con el móvil por USB. La app puede bajarla de la página oficial "
        + "de Google y guardarla solo en su propia carpeta. Al bajarla aceptas los términos de Google.";
    public const string AdbTerms = "Ver los términos de Google";
    public const string AdbInstall = "Bajar adb de Google";
    public const string AdbInstalling = "Bajando adb…";
    public const string AdbUnsupported = "Google no publica adb para este sistema. Instálalo con el gestor de paquetes.";

    public const string WirelessOpen = "Conectar por Wi-Fi…";
    public const string WirelessTitle = "Conectar por Wi-Fi";
    public const string WirelessClose = "Volver";
    public const string WirelessIntro =
        "El móvil y el PC tienen que estar en la misma red, y el móvil necesita Android 11 o superior.";
    public const string WirelessPairTitle = "La primera vez";
    public const string WirelessPairSteps =
        "1. En el móvil abre Ajustes > Opciones de desarrollador > Depuración inalámbrica y actívala.\n"
        + "2. Dentro, toca la opción de vincular con un código.\n"
        + "3. Escribe aquí lo que muestra esa ventana, sin cerrarla. La dirección suele aparecer sola.";
    public const string WirelessAddress = "Dirección IP y puerto";
    public const string WirelessCode = "Código";
    public const string WirelessPair = "Emparejar y conectar";
    public const string WirelessConnectTitle = "Si ya lo emparejaste";
    public const string WirelessConnectSteps =
        "Activa la depuración inalámbrica y el móvil aparecerá solo en la lista. Si no aparece, escribe la dirección "
        + "de la pantalla «Depuración inalámbrica». No es la misma de la ventana del código, y cambia cada vez que la activas.";
    public const string WirelessConnect = "Conectar";
    public const string WirelessSafetyTitle = "Seguridad";
    public const string WirelessSafety =
        "La conexión va cifrada y el móvil solo acepta a los PC emparejados, pero un PC emparejado puede manejarlo entero. "
        + "Úsala en redes de confianza y apaga la depuración inalámbrica al terminar. Para retirar este PC, tócalo en esa "
        + "misma pantalla del móvil y elige olvidarlo.";
    public const string WirelessPairing = "Emparejando…";
    public const string WirelessConnecting = "Conectando…";
    public const string WirelessConnected = "Conectado. Aparecerá en la lista de dispositivos.";
    public const string WirelessPairedNotFound =
        "Emparejado, pero el móvil no aparece en la red. Escribe abajo la dirección de la pantalla «Depuración inalámbrica» y pulsa «Conectar».";
    public const string Wireless = "Wi-Fi";
    public const string Disconnect = "Desconectar";

    public const string PcsTitle = "Otros equipos";
    public const string PcsEmpty = "Aún no has agregado ninguno.";
    public const string AddPcOpen = "Agregar un equipo…";
    public const string AddPcTitle = "Agregar un equipo";
    public const string AddPcIntro =
        "Sirve para otro PC, y para un móvil con la app de Remoices. Los dos equipos tienen que estar en la misma red. Se hace una "
        + "sola vez por cada uno.";
    public const string AddPcSteps =
        "1. En el otro PC abre el agente de Remoices. En el móvil abre la app y toca «Compartir esta pantalla».\n"
        + "2. Pulsa allí «Emparejar un equipo…».\n"
        + "3. Escribe aquí la dirección y el código que muestra.";
    public const string AddPcAddress = "Dirección";
    public const string AddPcCode = "Código";
    public const string AddPcPair = "Emparejar";
    public const string AddPcSafety =
        "La conexión va cifrada y ese equipo solo deja entrar a los que emparejaste. Este PC podrá verlo y manejarlo entero "
        + "mientras el agente esté abierto allí, o mientras el móvil comparta su pantalla. Allí se ve un aviso con un botón para cortar, y también se puede olvidar este PC.";
    public const string PcHint = "Abre el agente en ese PC, o comparte la pantalla desde ese móvil, y pulsa «Conectar».";
    public const string PcConnect = "Conectar";
    public const string PcWaitingScreen = "Conectado. Esperando la pantalla del otro equipo…";
    public const string PcScreenLabel = "Pantalla del otro PC";
    public const string PcLight = "Imagen ligera";
    public const string PcLightHelp =
        "A la mitad de tamaño: menos detalle, pero gasta menos en los dos PC y en la red. Sirve si el otro PC es lento o la imagen llega tarde.";
    public const string PcControl = "Manejar con ratón y teclado";
    public const string PcControlHelp =
        "Haz clic en la imagen y escribe: lo que pulses va al otro PC. Sin esto solo se ve, sin riesgo de tocar nada.";
    public const string PcFullScreen = "Pantalla completa";
    public const string PcSendKeys = "Enviar:";
    public const string PcSendKeysHelp =
        "Este PC se queda con estas teclas antes de que lleguen a la app, y por eso hay botones. Ctrl+Alt+Supr solo se puede pulsar allí.";
    public const string PhoneSendKeysHelp = "También con clic derecho para ir atrás y con el botón de la rueda para ir al inicio.";
    public const string PcWindowsKey = "Tecla Windows";
    public const string PcStatsHelp =
        "Imagen: tamaño, imágenes por segundo y datos recibidos. Con la pantalla quieta el otro PC no envía nada.\n"
        + "Retraso: desde que el otro PC captura la imagen hasta que esta app la dibuja. Es una estimación.\n"
        + "Red: lo que tarda un mensaje en ir y volver. Este PC: lo que gasta esta app aquí.";
    public const string PcShareClipboardHelp =
        "Lo que copies en un PC queda copiado también en el otro, mientras estés conectado y puedas manejarlo.\n"
        + "Eso incluye contraseñas, si las copias. Apagado, nada copiado pasa de uno a otro. Solo texto.";
    public const string PcClipboardTooLong = "El texto que copiaste es demasiado largo para enviarlo al otro PC. No se envió nada.";
    public const string PcSendHelp = "También puedes arrastrarlos hasta esta ventana. Quedan en la carpeta Descargas/Remoices del otro PC.";
    public const string PcSendTitle = "Elige los archivos para el otro PC";
    public const string PcSendDrop = "Suelta para enviar al otro PC";
    public const string PcSave = "Guardar";
    public const string PcDecline = "No guardar";
    public const string PcForget = "Olvidar este equipo";
    public const string PcForgetHelp =
        "Lo quita de la lista. Para que él tampoco deje entrar a este PC, olvida este PC también allí.";
    public const string PcsDamaged = "No se pudo leer la lista de equipos. Vuelve a agregar los que uses.";

    public const string Send = "Enviar archivos…";
    public const string SendHelp = "También puedes arrastrarlos hasta esta ventana. Quedan en Descargas. Un APK se instala, después de preguntarte.";
    public const string SendTitle = "Elige los archivos para el móvil";
    public const string SendDrop = "Suelta para enviar al móvil";
    public const string SendOnlyFiles = "Solo se pueden enviar archivos, no carpetas.";
    public const string Cancel = "Cancelar";
    public const string Install = "Instalar";

    public const string LiveStart = "Ver en vivo";
    public const string LiveStop = "Detener";
    public const string LiveStarting = "Conectando… Si tarda, desbloquea el móvil.";

    public const string Back = "Atrás";
    public const string BackHelp = "También con Esc o clic derecho. Si la pantalla del móvil está apagada, la enciende.";
    public const string Home = "Inicio";
    public const string HomeHelp = "También con el botón central del ratón";
    public const string Recents = "Recientes";

    public const string InputBlocked =
        "El móvil se ve, pero no deja que la app lo toque. En las opciones de desarrollador activa también "
        + "«Depuración USB (ajustes de seguridad)» y reinicia el móvil. Pasa sobre todo en Xiaomi, Redmi y POCO.";

    public const string ShareClipboard = "Compartir portapapeles";
    public const string ShareClipboardHelp =
        "Lo que copies en el móvil queda copiado en el PC, y Ctrl+V pega en el móvil lo que copiaste en el PC.\n"
        + "Eso incluye contraseñas, si las copias. Apagado, nada copiado pasa de uno a otro.";
    public const string ClipboardTooLong = "El texto copiado es demasiado largo para enviarlo al móvil. No se envió nada.";

    public const string Sound = "Oír el móvil en el PC";
    public const string SoundHelp = "Mientras tanto el móvil queda en silencio. Necesita Android 11 o superior.";
    public const string SoundRejected = "El móvil no deja capturar su sonido. Hace falta Android 11 o superior y, en Android 11, que esté desbloqueado al empezar.";

    public const string RecordStart = "Grabar video";
    public const string RecordStop = "Detener grabación";
    public const string RecordHelp =
        "Guarda en un MP4 lo que se ve, y también el sonido si lo oyes en el PC.\n"
        + "Todo lo que aparezca en la pantalla queda en el archivo, contraseñas incluidas.";
    public const string RecordFolder = "Abrir carpeta";

    public const string SizeLabel = "Resolución";
    public const string FrameRateLabel = "Fluidez";
    public const string BitRateLabel = "Calidad";
    public const string OriginalSize = "La del móvil";
    public const string Measuring = "Midiendo…";
    public const string StatsHelp =
        "Imagen: tamaño, imágenes por segundo y datos recibidos. Con la pantalla quieta el móvil envía pocas.\n"
        + "Retraso: desde que el móvil captura la imagen hasta que la app la dibuja. Es una estimación.\n"
        + "PC: lo que gasta esta app. Móvil: lo que gasta todo el móvil, y la temperatura de su batería.";

    public const string Capture = "Capturar pantalla";
    public const string Save = "Guardar imagen…";
    public const string Capturing = "Capturando…";
    public const string CaptureHint = "Pulsa «Ver en vivo» para ver la pantalla, o «Capturar pantalla» para guardar una imagen.";
    public const string SaveTitle = "Guardar imagen";
    public const string PngFiles = "Imagen PNG";
    public const string InvalidImage = "El móvil envió una imagen que no se puede abrir.";

    public const string CapturedWhileLive = "Captura lista. Puedes guardarla con «Guardar imagen…».";

    public static string MaxSize(int pixels) => $"Hasta {pixels} px";

    public static string FrameRate(int perSecond) => $"{perSecond} fps";

    public static string BitRate(int megabits) => $"{megabits} Mbps";

    public static string Reading(LiveReading reading)
    {
        PlaybackStats video = reading.Video;
        List<string> parts = VideoParts(video);
        if (video.PcDelay is { } pc)
        {
            parts.Add(reading.Delay is { } total
                ? $"retraso {total.Middle.TotalMilliseconds:F0} ms (±{total.Error.TotalMilliseconds:F0}), {pc.TotalMilliseconds:F0} en el PC"
                : $"retraso en el PC {pc.TotalMilliseconds:F0} ms");
        }

        parts.Add($"PC {reading.Pc.CpuPercent:F0} % y {reading.Pc.MemoryMegabytes:F0} MB");
        if (reading.PhoneCpuPercent is { } cpu)
        {
            parts.Add($"móvil {cpu:F0} %");
        }

        if (reading.PhoneTemperature is { } degrees)
        {
            parts.Add($"{degrees:F1} °C");
        }

        return string.Join("  ·  ", parts);
    }

    /// <param name="video">Lo medido en este PC. La hora de cada imagen ya viene en el reloj de aquí.</param>
    /// <param name="roundTrip">Lo que tarda un mensaje en ir al otro PC y volver, si ya se sabe.</param>
    /// <param name="load">Lo que gasta esta app.</param>
    public static string PcReading(PlaybackStats video, TimeSpan? roundTrip, ProcessLoad load)
    {
        List<string> parts = VideoParts(video);
        if (video.Age is { } age)
        {
            parts.Add($"retraso {Math.Max(0, age.TotalMilliseconds):F0} ms");
        }

        if (roundTrip is { } network)
        {
            parts.Add($"red {network.TotalMilliseconds:F0} ms");
        }

        parts.Add($"este PC {load.CpuPercent:F0} % y {load.MemoryMegabytes:F0} MB");
        return string.Join("  ·  ", parts);
    }

    public static string PcScreenName(string name, int width, int height) => width > 0 ? $"{name} ({width}×{height})" : name;

    public static string? PcScreenState(ScreenState state, bool isPhone = false) => state switch
    {
        ScreenState.Showing => null,
        ScreenState.Denied when isPhone => "El móvil dejó de compartir su pantalla. Compártela otra vez allí.",
        ScreenState.Protected when isPhone => "El móvil no deja ver lo que tiene delante. La imagen vuelve sola.",
        _ when isPhone => "El móvil no puede mostrar su pantalla ahora. Si no vuelve sola, deja de compartirla allí y empieza otra vez.",
        ScreenState.AskingPermission => "El otro PC está preguntando si deja ver su pantalla. Acéptalo allí.",
        ScreenState.Protected =>
            "El otro PC muestra una pantalla protegida: el bloqueo de Windows o un permiso de administrador. Ningún programa normal la "
            + "puede ver, así que hay que atenderla allí. La imagen vuelve sola.",
        ScreenState.Denied => "En el otro PC se dijo que no a compartir la pantalla. Para que pregunte otra vez, desconecta y vuelve a conectar.",
        _ => "El otro PC no puede mostrar su pantalla. El motivo queda en el registro del agente.",
    };

    public static string? PcClipboardState(ClipboardState state) => state switch
    {
        ClipboardState.Unavailable => "El otro PC no deja compartir el portapapeles.",
        ClipboardState.TooLong => "El texto que copiaste en el otro PC es demasiado largo, y no llegó aquí.",
        _ => null,
    };

    public static string PcSending(string name, int waiting) =>
        $"Enviando {name}…" + (waiting > 0 ? $" Faltan {waiting} más." : string.Empty);

    public static string PcSent(string name, string final) =>
        name == final ? $"{name} ya está en el otro PC." : $"{name} ya está en el otro PC como «{final}».";

    public static string PcNotSent(string name, FileProblem problem) => $"No se pudo enviar {name}. " + problem switch
    {
        FileProblem.Declined => "El otro PC no lo quiso.",
        FileProblem.NoSpace => "Al otro PC no le queda sitio en el disco.",
        _ => "El otro PC no lo pudo guardar.",
    };

    public static string PcSaveQuestion(string peer, string name, long size, string folder) =>
        $"{peer} quiere enviarte {name} ({Size(size)}). ¿Guardarlo en {folder}?";

    public static string PcArriving(string name) => $"Llega {name}…";

    public static string PcArrived(string name, string folder) => $"Llegó {name}. Está en {folder}";

    public static string PcNotArrived(string name, FileProblem? problem) => problem switch
    {
        null => $"No llegó {name}: lo cancelaron o se cortó la conexión.",
        FileProblem.NoSpace => $"No llegó {name}: no queda sitio en el disco.",
        _ => $"No llegó {name}: no se pudo escribir en la carpeta.",
    };

    public static string Size(long bytes) => bytes switch
    {
        < 1000 => $"{bytes} bytes",
        < 1_000_000 => $"{bytes / 1e3:F0} kB",
        < 1_000_000_000 => $"{bytes / 1e6:F1} MB",
        _ => $"{bytes / 1e9:F1} GB",
    };

    public static string? PcInputState(InputState state, bool isPhone = false) => state switch
    {
        InputState.ViewOnly when isPhone =>
            "Por ahora solo puedes ver el móvil. Para tocarlo desde aquí, abre allí la app, entra en «Compartir esta pantalla» y activa "
            + "«Permitir que lo manejen».",
        InputState.Refused when isPhone => "El móvil no aceptó el toque o el texto. Prueba otra vez.",
        InputState.Elevated =>
            "La ventana activa del otro PC corre como administrador, y Windows no deja que el agente la maneje. Elige otra ventana allí, o ciérrala.",
        InputState.Refused => "El otro PC no aceptó el ratón o el teclado. Puede tener delante una pantalla protegida.",
        InputState.ViewOnly => "Ese PC solo deja ver su pantalla, no manejarla.",
        _ => null,
    };

    public static string LiveEnded(string? problem) => $"El móvil dejó de enviar la pantalla. {problem}".TrimEnd();

    public static string LiveFailed(string reason) => $"No se pudo ver la pantalla en vivo. {reason}";

    public static string SoundFailed(string reason) => $"El video sigue sin sonido. {reason}";

    public static string Recording(TimeSpan elapsed) =>
        "Grabando " + elapsed.ToString(elapsed.TotalHours < 1 ? @"m\:ss" : @"h\:mm\:ss", CultureInfo.InvariantCulture);

    public static string RecordFailed(string reason) => $"No se pudo grabar. {reason}";

    public static string Recorded(int files, string? error)
    {
        string saved = files switch
        {
            0 => error is null ? "No se grabó nada." : string.Empty,
            1 => "Grabación guardada en tu carpeta de videos.",
            _ => $"Grabación guardada en {files} videos, uno por cada giro o cambio de resolución.",
        };
        return error is null ? saved : $"La grabación se detuvo. {error}\n{saved}".TrimEnd();
    }

    public static string Saved(string path) => $"Guardada en {path}";

    public static string CaptureFailed(string reason) => $"No se pudo capturar la pantalla. {reason}";

    public static string SaveFailed(string reason) => $"No se pudo guardar la imagen. {reason}";

    public static string AdbSource(Uri address) => $"Origen: {address}";

    public static string AdbInstallFailed(string reason) => $"No se pudo bajar adb. {reason}";

    public static string InstallQuestion(IReadOnlyList<string> apps, string phone) =>
        $"¿Instalar en {phone}?\n{string.Join('\n', apps)}\n\n"
        + "Si ya está instalada, se actualiza y conserva sus datos. Instala solo apps de un origen en el que confíes.";

    public static string Sending(string name, bool isApp, int waiting) =>
        (isApp ? $"Instalando {name}… Si el móvil pregunta algo, contéstalo allí." : $"Enviando {name}…")
        + (waiting > 0 ? $" Faltan {waiting} más." : string.Empty);

    public static string Sent(string name, string final) =>
        name == final ? $"{name} quedó en Descargas del móvil." : $"{name} quedó en Descargas del móvil como «{final}».";

    public static string Installed(string name) => $"{name} quedó instalada.";

    public static string SendCancelled(string name) => $"{name}: cancelado.";

    public static string SendFailed(string name, string? reason) =>
        reason is null ? SendCancelled(name) : $"No se pudo enviar {name}. {reason}";

    public static string InstallFailed(string name, string code, string reason) => $"No se instaló {name}. " + code switch
    {
        "INSTALL_FAILED_USER_RESTRICTED" or "INSTALL_FAILED_ABORTED" =>
            "El móvil no lo permitió. En Xiaomi, Redmi y POCO activa también «Instalar vía USB» en las opciones de desarrollador.",
        "INSTALL_FAILED_UPDATE_INCOMPATIBLE" =>
            "Ya hay una versión firmada por otro autor. Habría que desinstalarla primero, y eso borra sus datos.",
        "INSTALL_FAILED_VERSION_DOWNGRADE" => "El móvil ya tiene una versión más nueva.",
        "INSTALL_FAILED_INSUFFICIENT_STORAGE" => "El móvil no tiene espacio.",
        "INSTALL_FAILED_OLDER_SDK" => "La app necesita un Android más nuevo.",
        "INSTALL_FAILED_DEPRECATED_SDK_VERSION" => "La app es demasiado antigua para este Android.",
        "INSTALL_FAILED_NO_MATCHING_ABIS" => "La app es para otro tipo de procesador.",
        "INSTALL_FAILED_MISSING_SPLIT" => "Es solo una parte de la app: le faltan otros APK.",
        "INSTALL_FAILED_VERIFICATION_FAILURE" => "La protección del móvil la rechazó.",
        _ when code.StartsWith("INSTALL_PARSE_FAILED", StringComparison.Ordinal) || code == "INSTALL_FAILED_INVALID_APK" =>
            "El archivo está dañado o no es un APK válido.",
        _ => reason,
    };

    public static string WirelessFailed(WirelessProblem problem, string reason) => problem switch
    {
        WirelessProblem.WrongCode =>
            "El código no es correcto, o cerraste la ventana del móvil. Ábrela otra vez: cada vez muestra un código nuevo.",
        WirelessProblem.Unreachable =>
            "El móvil no contesta en esa dirección. Compárala con la que muestra ahora el móvil y comprueba que los dos están en la misma red.",
        WirelessProblem.NotPaired => "El móvil no reconoce a este PC. Emparéjalo con un código.",
        _ => $"No se pudo conectar por Wi-Fi. {reason}",
    };

    public static string PcForgetQuestion(string name) => $"¿Olvidar {name}? Para volver a entrar habrá que emparejarlo con un código nuevo.";

    public static string PcPaired(string name) => $"{name} quedó agregado.";

    public static string PcFailed(LinkProblem problem, string reason) => problem switch
    {
        LinkProblem.Unreachable =>
            "Ese equipo no contesta. Comprueba que el agente está abierto en ese PC, o que ese móvil comparte su pantalla, que la dirección es la que muestra ahora y que los dos "
            + "están en la misma red. Si todo eso está bien, puede que su cortafuegos no deje entrar: el archivo README.txt explica qué hacer.",
        LinkProblem.WrongCode => "El código no es correcto. Comprueba el que muestra ahora el otro equipo: cambia después de tres intentos.",
        LinkProblem.PairingClosed => "Ese equipo no está mostrando un código. Pulsa allí «Emparejar un equipo…» y escribe el que aparezca.",
        LinkProblem.NotPaired => "Ese equipo ya no reconoce a este PC. Agrégalo otra vez con un código.",
        LinkProblem.WrongMachine =>
            "En esa dirección contesta un equipo distinto del que emparejaste, así que no se conectó. Puede que la red le haya cambiado "
            + "la dirección. Si es el equipo correcto, agrégalo otra vez con un código.",
        LinkProblem.Version => "Los dos programas son de versiones distintas. Usa la misma en los dos equipos.",
        LinkProblem.Busy => "Ese equipo ya está conectado con otro.",
        LinkProblem.NoNotice => "Ese equipo no pudo mostrar su aviso de conexión, y sin él no deja entrar.",
        LinkProblem.Closed => "El otro equipo cortó la conexión.",
        _ => $"No se pudo hablar con ese equipo. {reason}",
    };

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

    private static List<string> VideoParts(PlaybackStats video)
    {
        List<string> parts = [$"{video.Width}×{video.Height}", $"{video.FramesPerSecond:F0} fps", $"{video.MegabitsPerSecond:F1} Mbps"];
        double skipped = video.ReceivedPerSecond - video.FramesPerSecond;
        if (skipped >= 2)
        {
            parts.Add($"{skipped:F0} por segundo sin dibujar");
        }

        return parts;
    }
}
