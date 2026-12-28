namespace RemoteDevices.Video;

/// <summary>No se pudo abrir o decodificar el video.</summary>
public sealed class VideoException : Exception
{
    public VideoException()
    {
    }

    public VideoException(string message)
        : base(message)
    {
    }

    public VideoException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
