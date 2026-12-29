using Microsoft.Win32.SafeHandles;
using RemoteDevices.Agent.Core.Screen;
using RemoteDevices.Agent.Linux.PipeWire;
using RemoteDevices.Agent.Linux.Portal;
using RemoteDevices.Link.Messages.Screen;

namespace RemoteDevices.Agent.Linux.Screen;

/// <summary>Las pantallas de un Linux con Wayland, que solo se ven si la persona lo acepta en el aviso de su escritorio.</summary>
internal sealed class WaylandScreens(WaylandDesktop desktop) : IScreenSource
{
    /// <summary>Hasta tener permiso no se sabe cuántas hay, y se anuncia una sin tamaño para que el visor pueda pedirla.</summary>
    public IReadOnlyList<ScreenInfo> List() => desktop.Session is { } session
        ? [.. session.Screens.Select((screen, index) => Describe(session, screen, index))]
        : [new ScreenInfo(IdOf(0), NameOf(0), 0, 0, true)];

    public IScreenCapture Open(string id, Action<ScreenState> state, CancellationToken cancellation)
    {
        IDisposable use = desktop.Use();
        try
        {
            PortalSession session = desktop.Open(state, cancellation);
            return new WaylandCapture(session, Find(session, id), use);
        }
        catch
        {
            use.Dispose();
            throw;
        }
    }

    /// <summary>La de ese nombre, o la primera.</summary>
    public static PortalScreen Find(PortalSession session, string id) =>
        int.TryParse(id, out int index) && index >= 0 && index < session.Screens.Count ? session.Screens[index] : session.Screens[0];

    /// <summary>El tamaño que anuncia el portal no son píxeles si la pantalla está ampliada, así que solo se dice el de las ya vistas.</summary>
    private static ScreenInfo Describe(PortalSession session, PortalScreen screen, int index)
    {
        ScreenSight sight = session.SightOf(screen.Node) ?? default;
        return new ScreenInfo(IdOf(index), NameOf(index), sight.Width, sight.Height, index == 0);
    }

    private static string IdOf(int index) => $"{index}";

    private static string NameOf(int index) => $"Pantalla {index + 1}";
}

/// <summary>Una de esas pantallas, abierta.</summary>
internal sealed class WaylandCapture : IScreenCapture, ICursorReader
{
    private static readonly TimeSpan StartLimit = TimeSpan.FromSeconds(10);

    private readonly PortalSession _session;
    private readonly PortalScreen _screen;
    private readonly ScreenStream _stream;
    private readonly IDisposable _use;

    public WaylandCapture(PortalSession session, PortalScreen screen, IDisposable use)
    {
        (_session, _use) = (session, use);
        SafeFileHandle remote;
        try
        {
            remote = session.OpenPipeWireAsync().GetAwaiter().GetResult();
        }
        catch (Exception error) when (error is PortalException or Tmds.DBus.Protocol.DBusExceptionBase)
        {
            throw new ScreenUnavailableException("El portal no dio las imágenes.", error);
        }

        _stream = new ScreenStream(remote, screen.Node, StartLimit);
        _screen = screen;
        session.Saw(screen.Node, new ScreenSight(Width, Height, null));
    }

    public int Width => _stream.Width;

    public int Height => _stream.Height;

    public ICursorReader? Cursor => _session.HasCursorApart ? this : null;

    public bool TryCapture(TimeSpan wait, out ScreenPixels pixels)
    {
        // Si alguien paró esto desde el escritorio, no se le vuelve a preguntar enseguida.
        if (_session.Closed.IsCancellationRequested)
        {
            throw new ScreenUnavailableException(ScreenState.Denied, "El escritorio dejó de compartir la pantalla.");
        }

        try
        {
            return _stream.TryTake(wait, out pixels);
        }
        finally
        {
            _session.IsStale |= _stream.IsLost;
        }
    }

    public void Release() => _stream.Release();

    public void Read(out CursorPosition position, out CursorShape? shape)
    {
        _stream.ReadCursor(out position, out shape);
        _session.Saw(_screen.Node, new ScreenSight(Width, Height, position.IsVisible ? (position.X, position.Y) : null));
    }

    public void Dispose()
    {
        _stream.Dispose();
        _use.Dispose();
    }
}
