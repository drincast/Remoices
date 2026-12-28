namespace RemoteDevices.Scrcpy;

/// <summary>Los primeros bits de cada cabecera. El resto es la hora, en microsegundos.</summary>
internal static class PacketFlags
{
    /// <summary>No trae video: anuncia el tamaño, al empezar y cada vez que el móvil gira.</summary>
    public const ulong Size = 1UL << 63;

    /// <summary>Trae la configuración del formato.</summary>
    public const ulong Config = 1UL << 62;

    public const ulong KeyFrame = 1UL << 61;

    public static TimeSpan Time(ulong flags) => TimeSpan.FromMicroseconds((long)(flags & (KeyFrame - 1)));
}
