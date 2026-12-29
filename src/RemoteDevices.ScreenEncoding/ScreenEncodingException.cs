namespace RemoteDevices.ScreenEncoding;

/// <summary>No se pudo comprimir la pantalla.</summary>
public sealed class ScreenEncodingException : Exception
{
    public ScreenEncodingException()
    {
    }

    public ScreenEncodingException(string message)
        : base(message)
    {
    }

    public ScreenEncodingException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
