using System.Globalization;
using RemoteDevices.Link.Identity;
using RemoteDevices.Link.Pairing;
using RemoteDevices.Link.Transport;

namespace RemoteDevices.Agent.Core;

/// <summary>Todos los textos que muestra el agente.</summary>
public static class AgentText
{
    public const string WindowTitle = "RemoteDevices: agente";
    public const string PeersTitle = "PC que pueden entrar";
    public const string HistoryTitle = "Historial de conexiones";
    public const string Forget = "Olvidar el elegido";
    public const string Cut = "Cortar";
    public const string NoticeTitle = "RemoteDevices: conexión abierta";

    public const string ShowCode = "Emparejar un PC…";
    public const string HideCode = "Ocultar el código";
    public const string PairingClosed =
        "Para dejar entrar a un PC por primera vez, muestra un código y escríbelo en la app RemoteDevices de ese PC.";

    public const string PairingBlocked =
        "Mientras haya alguien conectado no se muestra ningún código, porque también lo vería. Para emparejar otro PC, corta antes.";

    public const string Waiting = "Esperando. Los PC emparejados pueden entrar mientras esta ventana esté abierta.";

    public const string DamagedPeers =
        "No se pudo leer la lista de PC emparejados, así que no entra ninguno. Vuelve a emparejar los que uses.";

    public static string PortBusy(int port) =>
        $"El puerto {port} ya está ocupado. Puede que el agente ya esté abierto en este PC.";

    public static string Failed(string reason) => $"El agente no pudo empezar: {reason}";

    public static string Notice(string peer) => $"{peer} está viendo y manejando este PC";

    public static string Connected(string peer) => $"Conectado ahora: {peer}";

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
        return $"Escríbelo en el otro PC. Dura {Math.Max(0, (int)left.TotalMinutes)}:{Math.Max(0, left.Seconds):00} y {attempts}. "
            + "No se lo des a nadie que te escriba o te llame pidiéndolo.";
    }

    public static string Peer(TrustedPeer peer)
    {
        ArgumentNullException.ThrowIfNull(peer);

        // La huella distingue a dos PC con el mismo nombre.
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
            _ => $"Se olvidó {entry.Name}",
        };
        string from = entry.Address is null ? string.Empty : $"  [{entry.Address}]";
        return $"{entry.At:dd/MM HH:mm}  {what}{from}";
    }

    private static string Lasted(TimeSpan? duration) => duration switch
    {
        null => string.Empty,
        { TotalMinutes: < 1 } => " (menos de un minuto)",
        { } time => $" ({(int)time.TotalHours}:{time.Minutes:00} h)",
    };
}
