namespace RemoteDevices.Adb;

/// <summary>adb respondió con un error, o respondió algo que no se esperaba.</summary>
public class AdbException : Exception
{
    public AdbException()
    {
    }

    public AdbException(string message)
        : base(message)
    {
    }

    public AdbException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
