using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using RemoteDevices.Agent.Windows.Native;

namespace RemoteDevices.Agent.Windows.Screen;

/// <summary>Un monitor y el lugar que ocupa en el escritorio de Windows, que puede empezar en números negativos.</summary>
internal readonly record struct Monitor(string Device, int Left, int Top, int Width, int Height, bool IsPrimary);

/// <summary>Pregunta a Windows qué monitores hay.</summary>
internal static unsafe class Monitors
{
    /// <summary>La principal va primero y las demás de izquierda a derecha.</summary>
    public static IReadOnlyList<Monitor> List()
    {
        var found = new List<Monitor>();
        GCHandle handle = GCHandle.Alloc(found);
        try
        {
            Display.EnumDisplayMonitors(0, 0, &Add, GCHandle.ToIntPtr(handle));
        }
        finally
        {
            handle.Free();
        }

        return [.. found.OrderByDescending(monitor => monitor.IsPrimary).ThenBy(monitor => monitor.Left).ThenBy(monitor => monitor.Top)];
    }

    [UnmanagedCallersOnly]
    private static int Add(nint monitor, nint context, Rect* area, nint data)
    {
        var info = new MonitorInfo { Size = (uint)Unsafe.SizeOf<MonitorInfo>() };
        if (Display.GetMonitorInfo(monitor, ref info) != 0 && info.Area is { Width: > 0, Height: > 0 })
        {
            ((List<Monitor>)GCHandle.FromIntPtr(data).Target!).Add(new Monitor(
                new string(info.Device),
                info.Area.Left,
                info.Area.Top,
                info.Area.Width,
                info.Area.Height,
                (info.Flags & MonitorInfo.Primary) != 0));
        }

        return 1;
    }
}
