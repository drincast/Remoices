using System.Runtime.CompilerServices;
using RemoteDevices.Agent.Core.Input;
using RemoteDevices.Agent.Windows.Native;
using RemoteDevices.Agent.Windows.Screen;
using RemoteDevices.Link.Messages.Input;
using Monitor = RemoteDevices.Agent.Windows.Screen.Monitor;

namespace RemoteDevices.Agent.Windows.Input;

/// <summary>Mueve el ratón y pulsa teclas con SendInput, igual que lo haría un ratón o un teclado conectado.</summary>
public sealed unsafe class WindowsInput : IInputDevice
{
    private const long MonitorsLast = 1000;

    private const ushort Shift = 0xA0;

    private readonly Dictionary<char, ushort> _characters = [];
    private IReadOnlyList<Monitor> _monitors = [];
    private long _listed = -MonitorsLast;

    public InputState State => ForegroundWindow.IsOutOfReach() ? InputState.Elevated : InputState.Ready;

    public void Move(PointerPlace place)
    {
        if (Environment.TickCount64 - _listed >= MonitorsLast)
        {
            (_monitors, _listed) = (Monitors.List(), Environment.TickCount64);
        }

        if (_monitors.Count == 0)
        {
            return;
        }

        Monitor monitor = _monitors.FirstOrDefault(monitor => monitor.Device == place.ScreenId, _monitors[0]);
        (int x, int y) = place.In(monitor.Width, monitor.Height);
        int left = InputApi.GetSystemMetrics(InputApi.VirtualScreenX);
        int top = InputApi.GetSystemMetrics(InputApi.VirtualScreenY);
        Send(new MouseEvent
        {
            X = ToDesktop(monitor.Left + x - left, InputApi.GetSystemMetrics(InputApi.VirtualScreenWidth)),
            Y = ToDesktop(monitor.Top + y - top, InputApi.GetSystemMetrics(InputApi.VirtualScreenHeight)),
            Flags = MouseEvent.Move | MouseEvent.Absolute | MouseEvent.VirtualDesktop,
        });
    }

    public void Press(PointerButton button, bool isDown)
    {
        // Si allí están cambiados para una mano zurda, Windows vuelve a cambiar lo que se le mande.
        if (InputApi.GetSystemMetrics(InputApi.SwappedButtons) != 0)
        {
            button = button switch
            {
                PointerButton.Left => PointerButton.Right,
                PointerButton.Right => PointerButton.Left,
                _ => button,
            };
        }

        (uint down, uint up, int data) = button switch
        {
            PointerButton.Left => (MouseEvent.LeftDown, MouseEvent.LeftUp, 0),
            PointerButton.Right => (MouseEvent.RightDown, MouseEvent.RightUp, 0),
            PointerButton.Middle => (MouseEvent.MiddleDown, MouseEvent.MiddleUp, 0),
            PointerButton.Back => (MouseEvent.ExtraDown, MouseEvent.ExtraUp, 1),
            _ => (MouseEvent.ExtraDown, MouseEvent.ExtraUp, 2),
        };
        Send(new MouseEvent { Flags = isDown ? down : up, Data = data });
    }

    public void Turn(int right, int up)
    {
        if (up != 0)
        {
            Send(new MouseEvent { Flags = MouseEvent.Wheel, Data = up });
        }

        if (right != 0)
        {
            Send(new MouseEvent { Flags = MouseEvent.HorizontalWheel, Data = right });
        }
    }

    public void Press(RemoteKey key, bool isDown)
    {
        var found = VirtualKey.Of(key);
        Send(KeyOf(found.Code, isDown, found.IsExtended, ActiveLayout()));
    }

    public void Press(char character, bool isDown)
    {
        nint layout = ActiveLayout();
        if (isDown)
        {
            if (VirtualKey.Of(character, InputApi.VkKeyScanEx(character, layout), out _) is not { } key)
            {
                return;
            }

            // Si el signo pide mayúsculas no se añaden: el visor ya dice cuáles se mantienen, y aquí importa la tecla.
            _characters[character] = key;
            Send(KeyOf(key, true, false, layout));
        }
        else if (_characters.Remove(character, out ushort pressed))
        {
            Send(KeyOf(pressed, false, false, layout));
        }
    }

    public void Type(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        nint layout = ActiveLayout();
        bool capitals = (InputApi.GetKeyState(InputApi.CapsLock) & 1) != 0;
        var events = new List<InputEvent>(text.Length * 2);
        foreach (char character in text)
        {
            AddTyped(events, character, layout, capitals);
        }

        Send([.. events]);
    }

    public void Dispose()
    {
        // SendInput no guarda nada.
    }

    /// <summary>
    /// Coordenada absoluta de Windows, que reparte el escritorio entero en 65536 partes. Se redondea hacia arriba para que
    /// al volver a píxeles dé justo el pedido.
    /// </summary>
    internal static int ToDesktop(int pixel, int size) => (int)((((long)pixel * 65536) + size - 1) / size);

    /// <summary>
    /// Las letras, los números y el espacio se escriben con su tecla de verdad, porque algunos programas miran la tecla y no el
    /// texto. Lo demás va como texto: así salen los acentos y la ñ aunque aquel teclado no los tenga.
    /// </summary>
    internal static void AddTyped(List<InputEvent> events, char character, nint layout, bool capitals)
    {
        bool simple = character is ' ' or (>= '0' and <= '9') || (char.IsAsciiLetter(character) && !capitals);
        short scan = simple ? InputApi.VkKeyScanEx(character, layout) : (short)-1;
        if (scan != -1 && VirtualKey.Of(character, scan, out bool shift) is { } key)
        {
            if (shift)
            {
                events.Add(KeyOf(Shift, true, false, layout));
            }

            events.Add(KeyOf(key, true, false, layout));
            events.Add(KeyOf(key, false, false, layout));
            if (shift)
            {
                events.Add(KeyOf(Shift, false, false, layout));
            }
        }
        else
        {
            events.Add(new InputEvent { Type = InputEvent.Keyboard, Key = new() { ScanCode = character, Flags = KeyboardEvent.Unicode } });
            events.Add(new InputEvent
            {
                Type = InputEvent.Keyboard,
                Key = new() { ScanCode = character, Flags = KeyboardEvent.Unicode | KeyboardEvent.Up },
            });
        }
    }

    private static InputEvent KeyOf(ushort key, bool isDown, bool isExtended, nint layout) => new()
    {
        Type = InputEvent.Keyboard,
        Key = new()
        {
            VirtualKey = key,
            ScanCode = (ushort)InputApi.MapVirtualKeyEx(key, InputApi.ToScanCode, layout),
            Flags = (isDown ? 0 : KeyboardEvent.Up) | (isExtended ? KeyboardEvent.Extended : 0),
        },
    };

    /// <summary>El idioma del teclado se elige en cada ventana, así que se mira el de la activa.</summary>
    private static nint ActiveLayout() =>
        InputApi.GetKeyboardLayout(InputApi.GetWindowThreadProcessId(InputApi.GetForegroundWindow(), out _));

    private static void Send(MouseEvent pointer) => Send(new InputEvent { Type = InputEvent.Mouse, Pointer = pointer });

    private static void Send(params ReadOnlySpan<InputEvent> events)
    {
        fixed (InputEvent* first = events)
        {
            if (events.Length > 0 && InputApi.SendInput((uint)events.Length, first, Unsafe.SizeOf<InputEvent>()) != events.Length)
            {
                throw new InputRefusedException("Windows no aceptó el ratón o el teclado.");
            }
        }
    }
}
