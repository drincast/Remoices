using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace RemoteDevices.Agent.Core;

/// <summary>Direcciones de este PC en la red local, para escribirlas en el otro.</summary>
public static class LocalAddresses
{
    public static IReadOnlyList<string> Find()
    {
        IReadOnlyList<string> found = FromAdapters();
        return found.Count > 0 ? found : FromRoute();
    }

    /// <summary>La dirección con la que este PC saldría a la red. No envía nada: solo le pregunta al sistema.</summary>
    private static IReadOnlyList<string> FromRoute()
    {
        try
        {
            using var probe = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            probe.Connect(new IPAddress([10, 255, 255, 255]), 9);
            return probe.LocalEndPoint is IPEndPoint { Address: var address } && !IPAddress.IsLoopback(address) ? [address.ToString()] : [];
        }
        catch (SocketException)
        {
            return [];
        }
    }

    private static IReadOnlyList<string> FromAdapters()
    {
        try
        {
            return
            [
                .. NetworkInterface.GetAllNetworkInterfaces()
                    .Where(n => n.OperationalStatus == OperationalStatus.Up
                        && n.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel))
                    .Select(n => n.GetIPProperties())

                    // Las redes virtuales, como las de Docker o Hyper-V, no tienen puerta de enlace.
                    .OrderByDescending(p => p.GatewayAddresses.Count > 0)
                    .SelectMany(p => p.UnicastAddresses)
                    .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork)
                    .Select(a => a.Address.ToString())
                    .Take(3),
            ];
        }
        catch (NetworkInformationException)
        {
            return [];
        }
    }
}
