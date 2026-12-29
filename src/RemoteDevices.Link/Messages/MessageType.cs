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
}
