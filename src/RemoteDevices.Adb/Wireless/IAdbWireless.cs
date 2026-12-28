namespace RemoteDevices.Adb.Wireless;

/// <summary>
/// La depuración inalámbrica de Android 11 en adelante. Un código une el móvil con este PC una sola vez,
/// y desde entonces la conexión va cifrada y solo la aceptan los PC emparejados.
/// </summary>
public interface IAdbWireless
{
    /// <summary>Móviles que se anuncian en la red. Vacío si este adb no sabe buscarlos.</summary>
    Task<IReadOnlyList<WirelessService>> FindAsync(CancellationToken cancellation = default);

    /// <summary>Empareja con el código que muestra el móvil. Devuelve el nombre con el que el móvil se anuncia.</summary>
    Task<string> PairAsync(string address, string code, CancellationToken cancellation = default);

    /// <summary>Conecta por dirección o por nombre. Si ya estaba conectado, no hace nada.</summary>
    Task ConnectAsync(string target, CancellationToken cancellation = default);

    Task DisconnectAsync(string serial, CancellationToken cancellation = default);
}
