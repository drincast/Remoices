using RemoteDevices.Agent.Core.Screen;
using RemoteDevices.Agent.Linux.Native;
using RemoteDevices.Link.Messages.Screen;

namespace RemoteDevices.Agent.Linux.Screen;

/// <summary>Las pantallas de un Linux con X11.</summary>
/// <param name="display">Servidor X, o null para el de esta sesión.</param>
public sealed class X11Screens(string? display = null) : IScreenSource
{
    public IReadOnlyList<ScreenInfo> List()
    {
        using var x = XConnection.Open(display);
        IReadOnlyList<X11Monitor> monitors = X11Monitors.List(x);
        bool hasPrimary = monitors.Any(monitor => monitor.IsPrimary);
        return [.. monitors.Select((monitor, index) => new ScreenInfo(
            monitor.Name, $"Pantalla {index + 1}", monitor.Width, monitor.Height, hasPrimary ? monitor.IsPrimary : index == 0))];
    }

    public IScreenCapture Open(string id, Action<ScreenState> state, CancellationToken cancellation) => new X11Capture(display, id);
}
