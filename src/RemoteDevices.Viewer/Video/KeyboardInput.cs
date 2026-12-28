using System.Collections.Frozen;
using Avalonia.Input;
using RemoteDevices.Scrcpy.Control;

namespace RemoteDevices.Viewer.Video;

/// <summary>
/// Pasa el teclado del PC al móvil. El texto llega ya armado por Windows o Linux, con sus acentos y en el idioma
/// del teclado; aquí solo se traducen las teclas que no escriben nada y las combinaciones con Ctrl.
/// </summary>
internal sealed class KeyboardInput
{
    private static readonly FrozenDictionary<Key, PhoneKey> Keys = new Dictionary<Key, PhoneKey>
    {
        [Key.Escape] = PhoneKey.Back,
        [Key.Enter] = PhoneKey.Enter,
        [Key.Back] = PhoneKey.Backspace,
        [Key.Delete] = PhoneKey.Delete,
        [Key.Tab] = PhoneKey.Tab,
        [Key.Up] = PhoneKey.Up,
        [Key.Down] = PhoneKey.Down,
        [Key.Left] = PhoneKey.Left,
        [Key.Right] = PhoneKey.Right,
        [Key.Home] = PhoneKey.LineStart,
        [Key.End] = PhoneKey.LineEnd,
        [Key.PageUp] = PhoneKey.PageUp,
        [Key.PageDown] = PhoneKey.PageDown,
    }.ToFrozenDictionary();

    private readonly VideoView _view;

    public KeyboardInput(VideoView view)
    {
        _view = view;
        view.KeyDown += OnKeyDown;
        view.TextInput += OnTextInput;
    }

    /// <summary>La tecla del móvil, o null si la tecla escribe algo o no le sirve al móvil.</summary>
    internal static (PhoneKey Key, PhoneModifiers Modifiers)? ToPhone(Key key, KeyModifiers modifiers)
    {
        // Con Alt o la tecla de Windows es del PC, como Alt+F4. En Windows, AltGr llega como Ctrl+Alt y escribe texto.
        if ((modifiers & (KeyModifiers.Alt | KeyModifiers.Meta)) != 0)
        {
            return null;
        }

        PhoneModifiers held = (modifiers.HasFlag(KeyModifiers.Shift) ? PhoneModifiers.Shift : 0)
            | (modifiers.HasFlag(KeyModifiers.Control) ? PhoneModifiers.Ctrl : 0);
        if (Keys.TryGetValue(key, out PhoneKey found))
        {
            return (found, held);
        }

        return modifiers.HasFlag(KeyModifiers.Control) && key is >= Key.A and <= Key.Z
            ? (PhoneKey.A + (key - Key.A), held)
            : null;
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (_view.Phone is { } phone && ToPhone(e.Key, e.KeyModifiers) is var (key, modifiers))
        {
            if (key == PhoneKey.V && _view.PasteCommand is { } paste)
            {
                paste.Execute(null);
            }
            else
            {
                phone.Press(key, modifiers);
            }

            e.Handled = true; // si no, Tab y las flechas saltarían a otro control de la ventana
        }
    }

    private void OnTextInput(object? sender, TextInputEventArgs e)
    {
        if (_view.Phone is { } phone && e.Text is { Length: > 0 } text)
        {
            phone.Type(text);
            e.Handled = true;
        }
    }
}
