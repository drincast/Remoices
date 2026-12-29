using System.Globalization;
using RemoteDevices.Link.Identity;
using RemoteDevices.Link.Messages.Files;
using RemoteDevices.Link.Pairing;
using RemoteDevices.Link.Transport;

namespace RemoteDevices.Agent.Core;

/// <summary>Todos los textos que muestra el agente.</summary>
public static class AgentText
{
    public const string WindowTitle = "RemoteDevices: agente";
    public const string PeersTitle = "Equipos que pueden entrar";
    public const string HistoryTitle = "Historial de conexiones";
    public const string Forget = "Olvidar el elegido";
    public const string Cut = "Cortar";
    public const string SendFile = "Enviar un archivo…";
    public const string PickFile = "Elige el archivo que quieres enviar";
    public const string PickFileAccept = "Enviar";
    public const string PickFileCancel = "Cancelar";
    public const string NoticeTitle = "RemoteDevices: conexión abierta";

    public const string ShowCode = "Emparejar un equipo…";
    public const string HideCode = "Ocultar el código";
    public const string PairingClosed =
        "Para dejar entrar a un PC o un móvil por primera vez, muestra un código y escríbelo allí, en la app RemoteDevices.";

    public const string PairingBlocked =
        "Mientras haya alguien conectado no se muestra ningún código, porque también lo vería. Para emparejar otro equipo, corta antes.";

    public const string Waiting = "Esperando. Los equipos emparejados pueden entrar mientras esta ventana esté abierta.";

    public const string DamagedPeers =
        "No se pudo leer la lista de equipos emparejados, así que no entra ninguno. Vuelve a emparejar los que uses.";

    public static string PortBusy(int port) =>
        $"El puerto {port} ya está ocupado. Puede que el agente ya esté abierto en este PC.";

    public static string Failed(string reason) => $"El agente no pudo empezar: {reason}";

    public static string Notice(string peer) => $"{peer} está viendo y manejando este PC";

    public static string Connected(string peer) => $"Conectado ahora: {peer}";

    public static string Receiving(string name, long bytes, long size, string peer) => $"Llega {name} de {peer}: {Percent(bytes, size)} %";

    public static string Received(string name, string folder) => $"Llegó {name}. Está en {folder}";

    public static string NotReceived(string name, FileProblem? problem) => problem switch
    {
        null => $"No llegó {name}: se canceló o se cortó la conexión.",
        FileProblem.NoSpace => $"No llegó {name}: no queda sitio en el disco.",
        _ => $"No llegó {name}: no se pudo escribir en la carpeta.",
    };

    public static string WaitingFor(string name, string peer) => $"Esperando a que {peer} acepte {name}";

    public static string Sending(string name, long bytes, long size, string peer) => $"Enviando {name} a {peer}: {Percent(bytes, size)} %";

    public static string Sent(string name, string peer) => $"{peer} ya tiene {name}";

    public static string NotSent(string name, string peer, FileProblem? problem) => problem switch
    {
        null => $"No se envió {name}: se cortó la conexión.",
        FileProblem.Declined => $"{peer} no quiso {name}.",
        FileProblem.NoSpace => $"No se envió {name}: a {peer} no le queda sitio en el disco.",
        _ => $"No se envió {name}: {peer} no lo pudo guardar.",
    };

    public static string Unreadable(string name) => $"No se envió {name}: no se pudo leer.";

    public static string Machine(string name, IReadOnlyList<string> addresses, int port)
    {
        string suffix = port == LinkPort.Default ? string.Empty : string.Create(CultureInfo.InvariantCulture, $":{port}");
        return addresses.Count == 0
            ? $"{name}. No hay red."
            : $"{name}. Dirección: {string.Join("  o  ", addresses.Select(a => a + suffix))}";
    }

    public static string PairingOpen(PairingOffer offer, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(offer);
        TimeSpan left = offer.ClosesAt - now;
        string attempts = offer.AttemptsLeft == 1 ? "queda 1 intento" : $"quedan {offer.AttemptsLeft} intentos";
        return $"Escríbelo en el otro equipo. Dura {Math.Max(0, (int)left.TotalMinutes)}:{Math.Max(0, left.Seconds):00} y {attempts}. "
            + "No se lo des a nadie que te escriba o te llame pidiéndolo.";
    }

    public static string Peer(TrustedPeer peer)
    {
        ArgumentNullException.ThrowIfNull(peer);

        // La huella distingue a dos equipos con el mismo nombre.
        return $"{peer.Name}   (desde el {peer.PairedAt.ToLocalTime():dd/MM/yyyy}, huella {peer.Id[..8]})";
    }

    public static string History(HistoryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        string what = entry.Event switch
        {
            HistoryEvent.Connected => $"{entry.Name} se conectó",
            HistoryEvent.Disconnected => $"{entry.Name} se desconectó{Lasted(entry.Duration)}",
            HistoryEvent.Paired => $"Se emparejó {entry.Name}",
            HistoryEvent.PairingFailed => $"No se pudo emparejar {entry.Name}",
            HistoryEvent.Refused => $"No se dejó entrar a {entry.Name}",
            HistoryEvent.ReceivedFiles => $"{entry.Name} dejó archivos en este PC",
            HistoryEvent.SentFiles => $"Se enviaron archivos a {entry.Name}",
            _ => $"Se olvidó {entry.Name}",
        };
        string from = entry.Address is null ? string.Empty : $"  [{entry.Address}]";
        return $"{entry.At:dd/MM HH:mm}  {what}{from}";
    }

    private static long Percent(long bytes, long size) => size == 0 ? 100 : (long)(100.0 * bytes / size);

    private static string Lasted(TimeSpan? duration) => duration switch
    {
        null => string.Empty,
        { TotalMinutes: < 1 } => " (menos de un minuto)",
        { } time => $" ({(int)time.TotalHours}:{time.Minutes:00} h)",
    };
}
