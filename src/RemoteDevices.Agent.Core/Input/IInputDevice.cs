using RemoteDevices.Link.Messages.Input;

namespace RemoteDevices.Agent.Core.Input;

/// <summary>
/// El ratón y el teclado de este PC, como si los moviera quien está conectado. No lleva la cuenta de lo que está pulsado:
/// de eso se encarga <see cref="InputFeature"/>. Se abre uno por conexión.
/// </summary>
public interface IInputDevice : IDisposable
{
    /// <summary>Si ahora se puede manejar. Se pregunta seguido, así que debe contestar rápido.</summary>
    InputState State { get; }

    void Move(PointerPlace place);

    void Press(PointerButton button, bool isDown);

    /// <param name="right">Hacia la derecha, en partes de <see cref="PointerWheel.Step"/>.</param>
    /// <param name="up">Hacia arriba, igual.</param>
    void Turn(int right, int up);

    void Press(RemoteKey key, bool isDown);

    /// <summary>Pulsa la tecla que escribe ese signo en el teclado de este PC. Si no hay ninguna, no hace nada.</summary>
    void Press(char character, bool isDown);

    /// <summary>Escribe un texto. No hay ninguna tecla mantenida.</summary>
    void Type(string text);
}

/// <summary>El sistema no aceptó lo que se le mandó.</summary>
public sealed class InputRefusedException : Exception
{
    public InputRefusedException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }

    public InputRefusedException()
        : this("El sistema no aceptó el ratón o el teclado.")
    {
    }

    public InputRefusedException(string message)
        : this(message, null)
    {
    }
}
