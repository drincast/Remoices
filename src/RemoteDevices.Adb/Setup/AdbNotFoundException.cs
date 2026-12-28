namespace RemoteDevices.Adb.Setup;

/// <summary>No hay un servidor adb en marcha ni se encontró el programa para iniciarlo.</summary>
public sealed class AdbNotFoundException : AdbException
{
    public AdbNotFoundException()
        : base("No se encontró adb en este PC.")
    {
    }

    public AdbNotFoundException(string message)
        : base(message)
    {
    }

    public AdbNotFoundException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
