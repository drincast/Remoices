using System.Collections.Frozen;
using Avalonia.Controls;
using Avalonia.Input;
using RemoteDevices.Link.Messages.Input;

namespace RemoteDevices.Viewer.Video;

/// <summary>
/// Pasa el teclado al otro PC. Lo que escribe texto va como texto, ya con sus acentos, para que no importe si los dos
/// teclados son de idiomas distintos. Las demás teclas y las combinaciones con Ctrl o Alt van como teclas.
/// </summary>
/// <remarks>La tecla de Windows y sus combinaciones son de este PC: el sistema se las queda antes.</remarks>
internal sealed class PcKeyboardInput
{
    private static readonly FrozenDictionary<Key, RemoteKey> Keys = new Dictionary<Key, RemoteKey>
    {
        [Key.Enter] = RemoteKey.Enter,
        [Key.Escape] = RemoteKey.Escape,
        [Key.Back] = RemoteKey.Backspace,
        [Key.Tab] = RemoteKey.Tab,
        [Key.Insert] = RemoteKey.Insert,
        [Key.Delete] = RemoteKey.Delete,
        [Key.Home] = RemoteKey.Home,
        [Key.End] = RemoteKey.End,
        [Key.PageUp] = RemoteKey.PageUp,
        [Key.PageDown] = RemoteKey.PageDown,
        [Key.Left] = RemoteKey.Left,
        [Key.Up] = RemoteKey.Up,
        [Key.Right] = RemoteKey.Right,
        [Key.Down] = RemoteKey.Down,
        [Key.PrintScreen] = RemoteKey.PrintScreen,
        [Key.Pause] = RemoteKey.Pause,
        [Key.Apps] = RemoteKey.Menu,
        [Key.LeftShift] = RemoteKey.ShiftLeft,
        [Key.RightShift] = RemoteKey.ShiftRight,
        [Key.LeftCtrl] = RemoteKey.ControlLeft,
        [Key.RightCtrl] = RemoteKey.ControlRight,
        [Key.LeftAlt] = RemoteKey.AltLeft,
        [Key.F1] = RemoteKey.F1,
        [Key.F2] = RemoteKey.F2,
        [Key.F3] = RemoteKey.F3,
        [Key.F4] = RemoteKey.F4,
        [Key.F5] = RemoteKey.F5,
        [Key.F6] = RemoteKey.F6,
        [Key.F7] = RemoteKey.F7,
        [Key.F8] = RemoteKey.F8,
        [Key.F9] = RemoteKey.F9,
        [Key.F10] = RemoteKey.F10,
        [Key.F11] = RemoteKey.F11,
        [Key.F12] = RemoteKey.F12,
    }.ToFrozenDictionary();

    private readonly PcView _view;

    // Lo que se mandó al bajar cada tecla. Al subir se manda lo mismo, aunque ya no se mantenga Ctrl.
    private readonly Dictionary<Key, (RemoteKey Key, char Character)> _down = [];

    // Qué escribe cada tecla sola. Con Ctrl apretado el sistema ya no lo dice, así que se aprende al escribir.
    private readonly Dictionary<PhysicalKey, char> _learned = [];

    public PcKeyboardInput(PcView view)
    {
        _view = view;
        view.KeyDown += OnKeyDown;
        view.KeyUp += OnKeyUp;
        view.TextInput += OnTextInput;
        view.LostFocus += (_, _) => Release();
        view.AttachedToVisualTree += (_, _) => Watch(added: true);
        view.DetachedFromVisualTree += (_, _) => Watch(added: false);
    }

    /// <summary>La tecla de Windows se queda aquí, y por eso no se cuenta.</summary>
    internal static HeldKeys ToRemote(KeyModifiers modifiers) =>
        (modifiers.HasFlag(KeyModifiers.Shift) ? HeldKeys.Shift : 0)
        | (modifiers.HasFlag(KeyModifiers.Control) ? HeldKeys.Control : 0)
        | (modifiers.HasFlag(KeyModifiers.Alt) ? HeldKeys.Alt : 0);

    /// <summary>Qué tecla mandar, o null si escribe texto o es de este PC.</summary>
    /// <param name="key">La tecla.</param>
    /// <param name="modifiers">Las que se mantienen.</param>
    /// <param name="symbol">Lo que dice el sistema que escribiría.</param>
    /// <param name="learned">Lo que se vio que escribe sola, si se sabe.</param>
    internal static (RemoteKey Key, char Character)? ToRemote(Key key, KeyModifiers modifiers, string? symbol, char? learned)
    {
        if (modifiers.HasFlag(KeyModifiers.Meta))
        {
            return null;
        }

        if (Keys.TryGetValue(key, out RemoteKey found))
        {
            return (found, default);
        }

        if ((modifiers & (KeyModifiers.Control | KeyModifiers.Alt)) == 0)
        {
            return null;
        }

        char? plain = PlainOf(key);
        char? written = Printable(symbol);

        // En Windows, AltGr llega como Ctrl+Alt. Si escribe algo distinto de la tecla sola, es un signo como @ y no una orden.
        bool isAltGr = modifiers.HasFlag(KeyModifiers.Control | KeyModifiers.Alt)
            && written is { } sign
            && char.ToLowerInvariant(sign) != plain;
        return !isAltGr && (plain ?? learned ?? written) is { } character ? (RemoteKey.Character, character) : null;
    }

    private static char? PlainOf(Key key) => key switch
    {
        >= Key.A and <= Key.Z => (char)('a' + (key - Key.A)),
        >= Key.D0 and <= Key.D9 => (char)('0' + (key - Key.D0)),
        >= Key.NumPad0 and <= Key.NumPad9 => (char)('0' + (key - Key.NumPad0)),
        Key.Space => ' ',
        Key.OemPlus or Key.Add => '+',
        Key.OemMinus or Key.Subtract => '-',
        Key.OemComma => ',',
        Key.OemPeriod or Key.Decimal => '.',
        Key.Multiply => '*',
        Key.Divide => '/',
        _ => null,
    };

    private static char? Printable(string? symbol) =>
        symbol is [var character] && !char.IsControl(character) && !char.IsSurrogate(character) ? character : null;

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (_view.Input is not { } pc)
        {
            return;
        }

        if (e.KeyModifiers == KeyModifiers.None && Printable(e.KeySymbol) is { } alone)
        {
            _learned[e.PhysicalKey] = alone;
        }

        char? learned = _learned.TryGetValue(e.PhysicalKey, out char known) ? known : null;
        if (ToRemote(e.Key, e.KeyModifiers, e.KeySymbol, learned) is { } found)
        {
            _down[e.Key] = found;
            Send(found, isDown: true, e.KeyModifiers);
            e.Handled = true; // si no, Tab y las flechas saltarían a otro control de la ventana
        }
        else if (e.Key == Key.RightAlt)
        {
            e.Handled = true; // AltGr: lo que escriba llega como texto
        }
    }

    private void OnKeyUp(object? sender, KeyEventArgs e)
    {
        if (_down.Remove(e.Key, out (RemoteKey Key, char Character) found))
        {
            Send(found, isDown: false, e.KeyModifiers);
            e.Handled = true;
        }
    }

    private void OnTextInput(object? sender, TextInputEventArgs e)
    {
        if (_view.Input is { } pc && e.Text is { Length: > 0 } text)
        {
            pc.Type(text);
            e.Handled = true;
        }
    }

    private void Send((RemoteKey Key, char Character) found, bool isDown, KeyModifiers modifiers)
    {
        if (found.Key == RemoteKey.Character)
        {
            _view.Input?.Press(found.Character, isDown, ToRemote(modifiers));
        }
        else
        {
            _view.Input?.Press(found.Key, isDown, ToRemote(modifiers));
        }
    }

    /// <summary>Al cambiar de ventana, lo que se suelte ya no llega aquí.</summary>
    private void Watch(bool added)
    {
        if (TopLevel.GetTopLevel(_view) is Window window)
        {
            window.Deactivated -= OnDeactivated;
            if (added)
            {
                window.Deactivated += OnDeactivated;
            }
        }
    }

    private void OnDeactivated(object? sender, EventArgs e) => Release();

    private void Release()
    {
        if (_down.Count > 0)
        {
            _down.Clear();
            _view.Input?.Release();
        }
    }
}
