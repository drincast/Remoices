using Microsoft.Extensions.Logging;
using RemoteDevices.Agent.Core.Screen;
using RemoteDevices.Agent.Windows.Native;
using RemoteDevices.Link.Messages.Screen;

namespace RemoteDevices.Agent.Windows.Screen;

/// <summary>Las pantallas de un PC con Windows.</summary>
public sealed class WindowsScreens(ILogger log) : IScreenSource
{
    public IReadOnlyList<ScreenInfo> List() =>
        [.. Monitors.List().Select((monitor, index) =>
            new ScreenInfo(monitor.Device, $"Pantalla {index + 1}", monitor.Width, monitor.Height, monitor.IsPrimary))];

    public IScreenCapture Open(string id, Action<ScreenState> state, CancellationToken cancellation)
    {
        ThrowIfProtected();
        IReadOnlyList<Monitor> monitors = Monitors.List();
        if (monitors.Count == 0)
        {
            throw new ScreenUnavailableException("Windows no tiene ninguna pantalla encendida.");
        }

        Monitor monitor = monitors.FirstOrDefault(monitor => monitor.Device == id, monitors[0]);
        try
        {
            return new DuplicationCapture(monitor);
        }
        catch (Exception error) when (error is ScreenUnavailableException { State: ScreenState.Failed } or DllNotFoundException or EntryPointNotFoundException)
        {
            // Pasa en máquinas virtuales, en escritorio remoto, con pantallas giradas y en portátiles con dos tarjetas.
            log.LogInformation("Copia rápida de pantalla no disponible, se usa la lenta: {Reason}", error.Message);
            return new GdiCapture(monitor);
        }
    }

    /// <summary>Windows no deja que un programa normal vea la pantalla de bloqueo ni la que pide permisos de administrador.</summary>
    internal static void ThrowIfProtected()
    {
        nint desktop = Display.OpenInputDesktop(0, 0, Display.DesktopReadObjects);
        if (desktop == 0)
        {
            throw new ScreenUnavailableException(ScreenState.Protected, "Windows muestra una pantalla protegida.");
        }

        Display.CloseDesktop(desktop);
    }
}
