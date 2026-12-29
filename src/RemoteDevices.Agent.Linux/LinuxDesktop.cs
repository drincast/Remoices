using Microsoft.Extensions.Logging;
using RemoteDevices.Agent.Core;
using RemoteDevices.Agent.Core.Clipboard;
using RemoteDevices.Agent.Core.Input;
using RemoteDevices.Agent.Core.Screen;
using RemoteDevices.Agent.Linux.Clipboard;
using RemoteDevices.Agent.Linux.Input;
using RemoteDevices.Agent.Linux.Portal;
using RemoteDevices.Agent.Linux.Screen;
using RemoteDevices.Link.Transport;

namespace RemoteDevices.Agent.Linux;

/// <summary>Elige cómo ver y manejar este escritorio.</summary>
public static class LinuxDesktop
{
    /// <summary>En Wayland también suele haber un X, pero solo enseña los programas viejos y el resto sale en negro.</summary>
    public static bool IsWayland =>
        !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY"))
        || Environment.GetEnvironmentVariable("XDG_SESSION_TYPE") == "wayland";

    private static bool IsGnome =>
        (Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? "").Split(':').Contains("GNOME", StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<AgentFeatureFactory> Features(AgentPaths paths, ILogger log)
    {
        if (IsWayland)
        {
            var desktop = new WaylandDesktop(paths.Permission, log);
            var wayland = new WaylandScreens(desktop);
            var keyboard = new WaylandKeyboard(GtkKeyboard.Find);
            var shared = new WaylandClipboard(desktop);
            return
            [
                session => new InputFeature(session, new WaylandInput(desktop, keyboard, IsGnome), log),
                session => new ScreenFeature(session, wayland, log),
                session => new ClipboardFeature(session, shared, log),
            ];
        }

        var screens = new X11Screens();
        try
        {
            screens.List();
        }
        catch (Exception error) when (error is InvalidOperationException or DllNotFoundException)
        {
            log.LogWarning(error, "No se puede ver este escritorio");
            return [session => new ClipboardFeature(session, new NoClipboard(), log)];
        }

        var clipboard = new X11Clipboard();
        return
        [
            session => new ScreenFeature(session, screens, log),
            session => new InputFeature(session, OpenInput(log), log),
            session => new ClipboardFeature(session, clipboard, log),
        ];
    }

    /// <summary>Si no se puede manejar, al menos que se vea.</summary>
    private static IInputDevice OpenInput(ILogger log)
    {
        try
        {
            return new X11Input();
        }
        catch (InvalidOperationException error)
        {
            log.LogWarning(error, "Este escritorio solo deja ver");
            return new NoInput();
        }
    }
}
