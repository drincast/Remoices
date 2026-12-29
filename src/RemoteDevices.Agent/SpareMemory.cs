using System.Runtime.Versioning;
using RemoteDevices.Agent.Core;
using RemoteDevices.Agent.Linux;

namespace RemoteDevices.Agent;

/// <summary>Al irse quien miraba, devuelve al sistema lo que se usó para mandarle la pantalla: el agente es un invitado en ese PC.</summary>
internal static class SpareMemory
{
    [SupportedOSPlatform("windows")]
    [SupportedOSPlatform("linux")]
    public static void ReturnWhenAlone(AgentHost host)
    {
        bool wasBusy = false;
        host.Changed += (_, _) =>
        {
            bool isBusy = host.ActivePeer is not null;
            if (wasBusy && !isBusy)
            {
                Return();
            }

            wasBusy = isBusy;
        };
    }

    [SupportedOSPlatform("windows")]
    [SupportedOSPlatform("linux")]
    private static void Return()
    {
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        if (OperatingSystem.IsLinux())
        {
            LinuxMemory.Return();
        }
    }
}
