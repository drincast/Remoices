namespace RemoteDevices.Scrcpy;

/// <summary>El móvil no pudo empezar a enviar su pantalla.</summary>
public sealed class ScrcpyException : Exception
{
    public ScrcpyException()
    {
    }

    public ScrcpyException(string message)
        : base(message)
    {
    }

    public ScrcpyException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
