using System.Diagnostics;
using System.Text;
using RemoteDevices.Agent.Core.Input;
using RemoteDevices.Agent.Linux.Portal;
using RemoteDevices.Agent.Linux.Screen;
using RemoteDevices.Link.Messages.Input;

namespace RemoteDevices.Agent.Linux.Input;

/// <summary>Maneja un escritorio Wayland por su portal, con el mismo permiso que la imagen. Antes de tenerlo no hace nada.</summary>
internal sealed class WaylandInput : IInputDevice
{
    private readonly WaylandDesktop _desktop;
    private readonly IDisposable _use;
    private readonly WaylandKeyboard _keyboard;
    private readonly HashSet<uint> _down = [];
    private readonly bool _isGnome;
    private (uint Node, ScaledPointer Pointer)? _scaled;
    private WheelSteps _up;
    private WheelSteps _right;

    /// <param name="desktop">El permiso.</param>
    /// <param name="keyboard">Con qué teclas se escribe.</param>
    /// <param name="isGnome">En GNOME una pantalla ampliada necesita otro camino para el ratón.</param>
    public WaylandInput(WaylandDesktop desktop, WaylandKeyboard keyboard, bool isGnome) =>
        (_desktop, _keyboard, _isGnome, _use) = (desktop, keyboard, isGnome, desktop.Use());

    public InputState State => _desktop.Session is { CanControl: false } ? InputState.ViewOnly : InputState.Ready;

    private PortalSession? Session => _desktop.Session is { CanControl: true } session ? session : null;

    public void Move(PointerPlace place)
    {
        if (Session is { } session)
        {
            PortalScreen screen = WaylandScreens.Find(session, place.ScreenId);
            ScreenSight sight = session.SightOf(screen.Node) ?? new ScreenSight(screen.Width, screen.Height, null);
            bool hasSize = screen is { Width: > 0, Height: > 0 };
            (int width, int height) = hasSize ? (screen.Width, screen.Height) : (sight.Width, sight.Height);
            var target = new PointerPoint(Scale(place.X, width), Scale(place.Y, height));
            if (_isGnome && hasSize && sight.Width > screen.Width)
            {
                MoveScaled(session, screen, sight, target);
            }
            else
            {
                session.Move(screen.Node, target.X, target.Y);
            }
        }
    }

    public void Press(PointerButton button, bool isDown) => Session?.Button(
        button switch
        {
            PointerButton.Left => 0x110,
            PointerButton.Right => 0x111,
            PointerButton.Middle => 0x112,
            PointerButton.Back => 0x113,
            _ => 0x114,
        },
        isDown);

    public void Turn(int right, int up)
    {
        if (_up.Add(up) is var steps && steps != 0)
        {
            Session?.Wheel(isSideways: false, -steps);
        }

        if (_right.Add(right) is var sideways && sideways != 0)
        {
            Session?.Wheel(isSideways: true, sideways);
        }
    }

    public void Press(RemoteKey key, bool isDown) => Press(Keysyms.Of(key), isDown);

    public void Press(char character, bool isDown) => Press(Keysyms.Of(new Rune(character)), isDown);

    public void Type(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (Session is not { } session)
        {
            return;
        }

        foreach (WaylandKey key in text.EnumerateRunes().SelectMany(_keyboard.Find))
        {
            Tap(session, key);
        }
    }

    public void Dispose() => _use.Dispose();

    private void MoveScaled(PortalSession session, PortalScreen screen, ScreenSight sight, PointerPoint target)
    {
        double scale = (double)sight.Width / screen.Width;
        if (_scaled is not { } scaled || scaled.Node != screen.Node)
        {
            _scaled = scaled = (screen.Node, new ScaledPointer(screen.Width, screen.Height, scale));
        }

        PointerPoint? seen = sight.Pointer is { } pointer ? new PointerPoint(pointer.X / scale, pointer.Y / scale) : null;
        PointerMove move = scaled.Pointer.To(target, seen, Stopwatch.GetElapsedTime(0));
        if (move.Place is { } place)
        {
            session.Move(screen.Node, place.X, place.Y);
        }

        if (move.Advance is { } advance)
        {
            session.MoveBy(advance.X, advance.Y);
        }
    }

    private static void Tap(PortalSession session, WaylandKey key)
    {
        if (key.Exact is not { } place)
        {
            session.Key(key.Keysym, isDown: true);
            session.Key(key.Keysym, isDown: false);
            return;
        }

        uint[] held = [.. (ReadOnlySpan<uint>)((place.Level & 1) != 0 ? [Keysyms.Shift] : []), .. (ReadOnlySpan<uint>)((place.Level & 2) != 0 ? [Keysyms.Level3] : [])];
        foreach (uint modifier in held)
        {
            session.Key(modifier, isDown: true);
        }

        session.Code(place.Code, isDown: true);
        session.Code(place.Code, isDown: false);
        foreach (uint modifier in held)
        {
            session.Key(modifier, isDown: false);
        }
    }

    /// <summary>Los programas repiten solos una tecla que sigue abajo, así que las repeticiones del visor se saltan.</summary>
    private void Press(uint keysym, bool isDown)
    {
        if (isDown ? _down.Add(keysym) : _down.Remove(keysym))
        {
            Session?.Key(keysym, isDown);
        }
    }

    private static double Scale(ushort part, int size) => part * (double)Math.Max(0, size - 1) / ushort.MaxValue;
}
