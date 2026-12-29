using System.Runtime.Versioning;
using RemoteDevices.Agent.Linux.Native;

namespace RemoteDevices.Agent.Linux;

/// <summary>La memoria de lo que no es .NET, como el codificador y GTK.</summary>
[SupportedOSPlatform("linux")]
public static class LinuxMemory
{
    /// <summary>Devuelve la que ya no se usa. En un Linux sin glibc no hace nada.</summary>
    public static void Return()
    {
        try
        {
            _ = LibC.Trim(0);
        }
        catch (EntryPointNotFoundException)
        {
            // Otra biblioteca de C, como la de Alpine, ya la devuelve sola.
        }
    }
}
