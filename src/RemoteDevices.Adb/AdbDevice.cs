namespace RemoteDevices.Adb;

public enum AdbDeviceState
{
    /// <summary>Conectado y con el permiso de depuración aceptado.</summary>
    Online,

    /// <summary>Falta aceptar el permiso en la pantalla del móvil.</summary>
    Unauthorized,

    Offline,

    /// <summary>Linux: el usuario no puede abrir el puerto USB (faltan reglas udev).</summary>
    NoPermissions,

    /// <summary>Recovery, sideload, bootloader y similares.</summary>
    Other,
}

/// <summary>Un dispositivo tal como lo lista adb.</summary>
public sealed record AdbDevice(string Serial, AdbDeviceState State, string RawState)
{
    public string? Model { get; init; }

    public string? TransportId { get; init; }
}
