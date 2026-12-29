using System.Runtime.InteropServices;
using RemoteDevices.Agent.Linux.Native;

namespace RemoteDevices.Agent.Linux.Screen;

/// <summary>Una pantalla y su lugar en el escritorio, en píxeles.</summary>
internal readonly record struct X11Monitor(string Name, int Left, int Top, int Width, int Height, bool IsPrimary)
{
    public bool Touches(X11.Rectangle area) =>
        area.X < Left + Width && area.X + area.Width > Left && area.Y < Top + Height && area.Y + area.Height > Top;
}

internal static unsafe class X11Monitors
{
    /// <summary>Las encendidas, con la principal primero.</summary>
    public static IReadOnlyList<X11Monitor> List(XConnection x)
    {
        XExtensions.MonitorInfo* found = XExtensions.RandRGetMonitors(x.Display, x.Root, 1, out int count);
        if (found is null)
        {
            return [];
        }

        var monitors = new List<X11Monitor>(count);
        for (int index = 0; index < count; index++)
        {
            ref XExtensions.MonitorInfo info = ref found[index];
            if (info is { Width: > 0, Height: > 0 })
            {
                nint name = X11.GetAtomName(x.Display, info.Name);
                monitors.Add(new X11Monitor(
                    Marshal.PtrToStringUTF8(name) ?? $"{index}", info.X, info.Y, info.Width, info.Height, info.IsPrimary != 0));
                X11.Free(name);
            }
        }

        XExtensions.RandRFreeMonitors(found);
        return [.. monitors.OrderByDescending(monitor => monitor.IsPrimary)];
    }
}
