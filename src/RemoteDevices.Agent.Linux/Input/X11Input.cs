using System.Text;
using RemoteDevices.Agent.Core.Input;
using RemoteDevices.Agent.Linux.Native;
using RemoteDevices.Agent.Linux.Screen;
using RemoteDevices.Link.Messages.Input;

namespace RemoteDevices.Agent.Linux.Input;

/// <summary>Mueve el ratón y pulsa teclas con XTEST, igual que lo haría un ratón o un teclado conectado.</summary>
public sealed class X11Input : IInputDevice
{
    private const long MonitorsLast = 1000;

    private const uint WheelUp = 4;
    private const uint WheelDown = 5;
    private const uint WheelLeft = 6;
    private const uint WheelRight = 7;

    private readonly XConnection _x;
    private readonly X11Keyboard _keyboard;
    private readonly HashSet<byte> _down = [];
    private readonly Dictionary<char, byte> _characters = [];
    private IReadOnlyList<X11Monitor> _monitors = [];
    private long _listed = -MonitorsLast;
    private int _turnedUp;
    private int _turnedRight;

    /// <param name="display">Servidor X, o null para el de esta sesión.</param>
    /// <exception cref="InvalidOperationException">Este servidor X no deja simular el ratón ni el teclado.</exception>
    public X11Input(string? display = null)
    {
        _x = XConnection.Open(display);
        try
        {
            if (XExtensions.TestQueryExtension(_x.Display, out _, out _, out _, out _) == 0)
            {
                throw new InvalidOperationException("A este servidor X le falta la extensión XTEST.");
            }
        }
        catch (Exception error) when (error is DllNotFoundException or InvalidOperationException)
        {
            _x.Dispose();
            throw new InvalidOperationException("No se puede simular el ratón ni el teclado.", error);
        }

        _keyboard = new X11Keyboard(_x);
    }

    public InputState State => InputState.Ready;

    public void Move(PointerPlace place)
    {
        if (Environment.TickCount64 - _listed >= MonitorsLast)
        {
            (_monitors, _listed) = (X11Monitors.List(_x), Environment.TickCount64);
        }

        if (_monitors.Count > 0)
        {
            X11Monitor monitor = _monitors.FirstOrDefault(monitor => monitor.Name == place.ScreenId, _monitors[0]);
            (int x, int y) = place.In(monitor.Width, monitor.Height);
            XExtensions.TestFakeMotion(_x.Display, -1, monitor.Left + x, monitor.Top + y, 0);
            X11.Flush(_x.Display);
        }
    }

    public void Press(PointerButton button, bool isDown)
    {
        uint number = button switch
        {
            PointerButton.Left => 1,
            PointerButton.Middle => 2,
            PointerButton.Right => 3,
            PointerButton.Back => 8,
            _ => 9,
        };
        XExtensions.TestFakeButton(_x.Display, number, isDown ? 1 : 0, 0);
        X11.Flush(_x.Display);
    }

    public void Turn(int right, int up)
    {
        // En X11 la rueda son botones, y solo hay pasos enteros. Lo que sobra espera a completar uno.
        Click(ref _turnedUp, up, WheelUp, WheelDown);
        Click(ref _turnedRight, right, WheelRight, WheelLeft);
        X11.Flush(_x.Display);
    }

    public void Press(RemoteKey key, bool isDown)
    {
        if (_keyboard.Find(Keysyms.Of(key)) is { } code)
        {
            Press(code, isDown);
            X11.Flush(_x.Display);
        }
    }

    public void Press(char character, bool isDown)
    {
        byte code;
        if (isDown)
        {
            if (_keyboard.FindForShortcut(character) is not { } found)
            {
                return;
            }

            _characters[character] = code = found;
        }
        else if (!_characters.Remove(character, out code))
        {
            return;
        }

        Press(code, isDown);
        X11.Flush(_x.Display);
    }

    public void Type(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        byte? shift = _keyboard.Find(Keysyms.Shift);
        byte? level3 = _keyboard.Find(Keysyms.Level3);
        foreach (Rune character in text.EnumerateRunes())
        {
            if (_keyboard.FindForText(character) is not { } key)
            {
                continue;
            }

            byte? first = key.NeedsShift ? shift : null;
            byte? second = key.NeedsLevel3 ? level3 : null;
            Press(first, isDown: true);
            Press(second, isDown: true);
            Press(key.Code, isDown: true);
            Press(key.Code, isDown: false);
            Press(second, isDown: false);
            Press(first, isDown: false);
        }

        X11.Flush(_x.Display);
    }

    public void Dispose()
    {
        _keyboard.Dispose();
        _x.Dispose();
    }

    private void Click(ref int turned, int more, uint forward, uint back)
    {
        turned += more;
        int steps = turned / PointerWheel.Step;
        turned -= steps * PointerWheel.Step;
        for (int step = Math.Abs(steps); step > 0; step--)
        {
            uint button = steps > 0 ? forward : back;
            XExtensions.TestFakeButton(_x.Display, button, 1, 0);
            XExtensions.TestFakeButton(_x.Display, button, 0, 0);
        }
    }

    /// <summary>
    /// X repite sola una tecla que sigue abajo, a la velocidad que eligió la persona. Las repeticiones del visor se
    /// saltan para no repetir el doble.
    /// </summary>
    private void Press(byte? code, bool isDown)
    {
        if (code is { } key && (isDown ? _down.Add(key) : _down.Remove(key)))
        {
            XExtensions.TestFakeKey(_x.Display, key, isDown ? 1 : 0, 0);
        }
    }
}
