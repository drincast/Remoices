namespace RemoteDevices.Scrcpy.Control;

/// <summary>Teclas y botones del móvil. Cada una vale lo mismo que su KEYCODE en Android.</summary>
public enum PhoneKey
{
    None = 0,
    Home = 3,

    /// <summary>Atrás. Si la pantalla está apagada, la enciende.</summary>
    Back = 4,
    Up = 19,
    Down = 20,
    Left = 21,
    Right = 22,
    A = 29,
    B = 30,
    C = 31,
    D = 32,
    E = 33,
    F = 34,
    G = 35,
    H = 36,
    I = 37,
    J = 38,
    K = 39,
    L = 40,
    M = 41,
    N = 42,
    O = 43,
    P = 44,
    Q = 45,
    R = 46,
    S = 47,
    T = 48,
    U = 49,
    V = 50,
    W = 51,
    X = 52,
    Y = 53,
    Z = 54,
    Tab = 61,
    Enter = 66,
    Backspace = 67,
    PageUp = 92,
    PageDown = 93,
    Delete = 112,
    LineStart = 122,
    LineEnd = 123,

    /// <summary>Aplicaciones recientes.</summary>
    Recents = 187,
}

/// <summary>Teclas que se mantienen mientras se pulsa otra. Valen lo mismo que META_*_ON en Android.</summary>
[Flags]
public enum PhoneModifiers
{
    None = 0,
    Shift = 0x1,
    Ctrl = 0x1000,
}
