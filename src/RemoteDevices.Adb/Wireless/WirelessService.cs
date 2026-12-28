namespace RemoteDevices.Adb.Wireless;

public enum WirelessServiceKind
{
    /// <summary>El móvil tiene abierta la ventana con el código.</summary>
    Pairing,

    /// <summary>El móvil acepta conexiones de los PC ya emparejados.</summary>
    Connect,
}

/// <summary>Un anuncio de un móvil en la red local.</summary>
public sealed record WirelessService(string Name, WirelessServiceKind Kind, string Address)
{
    internal const string PairingType = "_adb-tls-pairing._tcp";
    internal const string ConnectType = "_adb-tls-connect._tcp";

    /// <summary>Serie con la que adb lista al móvil cuando se conecta por este anuncio.</summary>
    public string Serial => $"{Name}.{ConnectType}";

    /// <summary>Lee la respuesta de "adb mdns services": nombre, tipo y dirección, separados por tabuladores.</summary>
    public static IReadOnlyList<WirelessService> Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return [.. text
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(ParseLine)
            .OfType<WirelessService>()];
    }

    private static WirelessService? ParseLine(string line)
    {
        if (line.Split('\t', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) is not [string name, string type, string address])
        {
            return null;
        }

        // Unas versiones de adb terminan el tipo en punto y otras no.
        return type.TrimEnd('.') switch
        {
            PairingType => new WirelessService(name, WirelessServiceKind.Pairing, address),
            ConnectType => new WirelessService(name, WirelessServiceKind.Connect, address),
            _ => null, // El modo antiguo, sin cifrar.
        };
    }
}
