using RemoteDevices.Link.Messages.Input;

namespace RemoteDevices.Agent.Windows.Input;

/// <summary>Código de Windows de cada tecla, y si es de las «extendidas».</summary>
/// <remarks>Sin la marca, Windows confunde las flechas y las de al lado con las del teclado numérico.</remarks>
internal readonly record struct VirtualKey(ushort Code, bool IsExtended)
{
    public static VirtualKey Of(RemoteKey key) => key switch
    {
        RemoteKey.Enter => new(0x0D, false),
        RemoteKey.Escape => new(0x1B, false),
        RemoteKey.Backspace => new(0x08, false),
        RemoteKey.Tab => new(0x09, false),
        RemoteKey.Insert => new(0x2D, true),
        RemoteKey.Delete => new(0x2E, true),
        RemoteKey.Home => new(0x24, true),
        RemoteKey.End => new(0x23, true),
        RemoteKey.PageUp => new(0x21, true),
        RemoteKey.PageDown => new(0x22, true),
        RemoteKey.Left => new(0x25, true),
        RemoteKey.Up => new(0x26, true),
        RemoteKey.Right => new(0x27, true),
        RemoteKey.Down => new(0x28, true),
        RemoteKey.PrintScreen => new(0x2C, true),
        RemoteKey.Pause => new(0x13, false),
        RemoteKey.Menu => new(0x5D, true),
        RemoteKey.ShiftLeft => new(0xA0, false),
        RemoteKey.ShiftRight => new(0xA1, false),
        RemoteKey.ControlLeft => new(0xA2, false),
        RemoteKey.ControlRight => new(0xA3, true),
        RemoteKey.AltLeft => new(0xA4, false),
        RemoteKey.MetaLeft => new(0x5B, true),
        >= RemoteKey.F1 and <= RemoteKey.F12 => new((ushort)(0x70 + (key - RemoteKey.F1)), false),
        _ => throw new ArgumentOutOfRangeException(nameof(key), key, "No es una tecla con código propio."),
    };

    /// <summary>La que escribe un signo en ese teclado, según lo que contesta Windows. Null si hace falta AltGr o no la hay.</summary>
    /// <param name="character">El signo.</param>
    /// <param name="scan">Lo que contesta VkKeyScanEx: la tecla abajo y lo que hay que mantener arriba, o -1.</param>
    /// <param name="needsShift">Hay que mantener mayúsculas.</param>
    public static ushort? Of(char character, short scan, out bool needsShift)
    {
        int held = (scan >> 8) & 0xFF;
        needsShift = held == 1;
        if (scan != -1 && held <= 1)
        {
            return (ushort)(scan & 0xFF);
        }

        // En un teclado ruso o griego no hay letras latinas, pero Ctrl+C sigue siendo la tecla de la C.
        char upper = char.ToUpperInvariant(character);
        needsShift = false;
        return upper is (>= 'A' and <= 'Z') or (>= '0' and <= '9') ? upper : null;
    }
}
