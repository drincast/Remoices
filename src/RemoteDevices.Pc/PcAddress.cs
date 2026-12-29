using System.Globalization;
using RemoteDevices.Link.Transport;

namespace RemoteDevices.Pc;

/// <summary>Dirección de otro PC: nombre o IP, y puerto si no es el normal.</summary>
public sealed record PcAddress(string Host, int Port)
{
    public static bool TryParse(string? text, out PcAddress address)
    {
        address = new PcAddress(string.Empty, LinkPort.Default);
        string typed = (text ?? string.Empty).Trim();

        // Una IPv6 lleva dos puntos por dentro: solo puede traer puerto si va entre corchetes.
        int colon = typed.LastIndexOf(':');
        bool hasPort = colon > 0 && (typed.IndexOf(':', StringComparison.Ordinal) == colon || typed[colon - 1] == ']');
        int port = LinkPort.Default;
        if (hasPort && (!int.TryParse(typed[(colon + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out port) || port is < 1 or > 65535))
        {
            return false;
        }

        string host = (hasPort ? typed[..colon] : typed).Trim('[', ']');
        if (Uri.CheckHostName(host) == UriHostNameType.Unknown)
        {
            return false;
        }

        address = new PcAddress(host, port);
        return true;
    }

    public override string ToString()
    {
        string host = Host.Contains(':', StringComparison.Ordinal) ? $"[{Host}]" : Host;
        return Port == LinkPort.Default ? Host : string.Create(CultureInfo.InvariantCulture, $"{host}:{Port}");
    }
}
