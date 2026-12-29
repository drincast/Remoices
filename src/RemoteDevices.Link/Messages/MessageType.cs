namespace RemoteDevices.Link.Messages;

/// <summary>Primer byte de cada mensaje. Los números son parte del protocolo: no se reutilizan ni se cambian.</summary>
public enum MessageType : byte
{
    // Antes de dejar entrar.
    Hello = 1,
    Welcome = 2,
    Refused = 3,
    PairingRound1 = 4,
    PairingRound2 = 5,
    PairingConfirmation = 6,

    // Con la conexión abierta.
    Ping = 16,
    Pong = 17,
    Goodbye = 18,
    DeviceKind = 19,

    // Pantalla.
    ScreenList = 32,
    ScreenStart = 33,
    ScreenStop = 34,
    ScreenState = 35,
    ScreenFrame = 36,
    ScreenFrameShown = 37,
    CursorShape = 38,
    CursorPosition = 39,

    // Ratón y teclado.
    PointerMove = 48,
    PointerButton = 49,
    PointerWheel = 50,
    Key = 51,
    Text = 52,
    InputRelease = 53,
    InputState = 54,

    // Texto copiado.
    ClipboardShare = 64,
    ClipboardText = 65,
    ClipboardState = 66,

    // Archivos. Los tres primeros van del que envía al que recibe, y los demás al revés.
    FileOffer = 80,
    FileChunk = 81,
    FileCancel = 82,
    FileReceived = 83,
    FileSaved = 84,
    FileRefuse = 85,
}
