using System.Text;
using RemoteDevices.Agent.Linux.Native;
using RemoteDevices.Link.Messages.Input;

namespace RemoteDevices.Agent.Linux.Input;

/// <summary>Nombre que X11 le da a cada tecla y a cada signo.</summary>
internal static class Keysyms
{
    public const uint Shift = 0xFFE1;

    /// <summary>AltGr.</summary>
    public const uint Level3 = 0xFE03;

    public static uint Of(RemoteKey key) => key switch
    {
        RemoteKey.Enter => 0xFF0D,
        RemoteKey.Escape => 0xFF1B,
        RemoteKey.Backspace => 0xFF08,
        RemoteKey.Tab => 0xFF09,
        RemoteKey.Insert => 0xFF63,
        RemoteKey.Delete => 0xFFFF,
        RemoteKey.Home => 0xFF50,
        RemoteKey.End => 0xFF57,
        RemoteKey.PageUp => 0xFF55,
        RemoteKey.PageDown => 0xFF56,
        RemoteKey.Left => 0xFF51,
        RemoteKey.Up => 0xFF52,
        RemoteKey.Right => 0xFF53,
        RemoteKey.Down => 0xFF54,
        RemoteKey.PrintScreen => 0xFF61,
        RemoteKey.Pause => 0xFF13,
        RemoteKey.Menu => 0xFF67,
        RemoteKey.ShiftLeft => Shift,
        RemoteKey.ShiftRight => 0xFFE2,
        RemoteKey.ControlLeft => 0xFFE3,
        RemoteKey.ControlRight => 0xFFE4,
        RemoteKey.AltLeft => 0xFFE9,
        RemoteKey.MetaLeft => 0xFFEB,
        >= RemoteKey.F1 and <= RemoteKey.F12 => 0xFFBE + (uint)(key - RemoteKey.F1),
        _ => throw new ArgumentOutOfRangeException(nameof(key), key, "No es una tecla con nombre propio."),
    };

    public static uint Of(Rune character) => character.Value switch
    {
        '\n' or '\r' => Of(RemoteKey.Enter),
        '\t' => Of(RemoteKey.Tab),
        _ => Gtk.UnicodeToKeyval((uint)character.Value),
    };

    /// <summary>El signo que escribe, o 0 si no escribe ninguno. Un acento suelto espera a otra letra, así que no cuenta.</summary>
    public static uint ToUnicode(nuint keysym) =>
        keysym is 0 or > uint.MaxValue or (>= 0xFE50 and <= 0xFE93) ? 0 : Gtk.KeyvalToUnicode((uint)keysym);
}
