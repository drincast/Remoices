namespace RemoteDevices.Link.Messages.Input;

/// <summary>
/// Teclas que no escriben nada por sí solas. Los números son parte del protocolo: no se reutilizan ni se cambian.
/// Las letras y los signos no están aquí: viajan como texto, o como el signo de la tecla en una combinación.
/// </summary>
public enum RemoteKey : byte
{
    /// <summary>No es una de estas teclas, sino la que escribe un signo.</summary>
    Character = 0,

    Enter = 1,
    Escape = 2,
    Backspace = 3,
    Tab = 4,
    Insert = 5,
    Delete = 6,
    Home = 7,
    End = 8,
    PageUp = 9,
    PageDown = 10,
    Left = 11,
    Up = 12,
    Right = 13,
    Down = 14,
    PrintScreen = 15,
    Pause = 16,
    Menu = 17,

    ShiftLeft = 20,
    ShiftRight = 21,
    ControlLeft = 22,
    ControlRight = 23,
    AltLeft = 24,
    MetaLeft = 25,

    F1 = 31,
    F2 = 32,
    F3 = 33,
    F4 = 34,
    F5 = 35,
    F6 = 36,
    F7 = 37,
    F8 = 38,
    F9 = 39,
    F10 = 40,
    F11 = 41,
    F12 = 42,

    /// <summary>Los tres botones de un móvil. Un PC no los tiene y no les hace caso.</summary>
    PhoneBack = 50,
    PhoneHome = 51,
    PhoneRecents = 52,
}

/// <summary>Teclas que se mantienen mientras se pulsa otra cosa.</summary>
[Flags]
public enum HeldKeys : byte
{
    None = 0,
    Shift = 1,
    Control = 2,
    Alt = 4,

    /// <summary>La tecla de Windows.</summary>
    Meta = 8,

    All = Shift | Control | Alt | Meta,
}

public static class RemoteKeys
{
    /// <summary>Es un botón de móvil, que en un teclado no existe.</summary>
    public static bool IsPhoneButton(this RemoteKey key) =>
        key is RemoteKey.PhoneBack or RemoteKey.PhoneHome or RemoteKey.PhoneRecents;

    /// <summary>A qué tecla de mantener corresponde, o ninguna.</summary>
    public static HeldKeys Holds(this RemoteKey key) => key switch
    {
        RemoteKey.ShiftLeft or RemoteKey.ShiftRight => HeldKeys.Shift,
        RemoteKey.ControlLeft or RemoteKey.ControlRight => HeldKeys.Control,
        RemoteKey.AltLeft => HeldKeys.Alt,
        RemoteKey.MetaLeft => HeldKeys.Meta,
        _ => HeldKeys.None,
    };
}
