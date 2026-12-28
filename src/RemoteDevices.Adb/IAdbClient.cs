namespace RemoteDevices.Adb;

/// <summary>Lo que la app necesita de adb. Habla con su servidor por TCP, sin abrir un proceso por orden.</summary>
public interface IAdbClient
{
    /// <summary>Versión interna del servidor. Falla si no hay ninguno en marcha.</summary>
    Task<int> GetServerVersionAsync(CancellationToken cancellation = default);

    /// <summary>Entrega la lista al empezar y cada vez que cambia. Termina si el servidor se cierra.</summary>
    IAsyncEnumerable<IReadOnlyList<AdbDevice>> TrackDevicesAsync(CancellationToken cancellation = default);

    /// <summary>Ejecuta una orden en el móvil y devuelve su salida sin alterar. Al cerrarla, la orden termina.</summary>
    Task<Stream> ExecuteAsync(string serial, string command, CancellationToken cancellation = default);

    /// <summary>Ejecuta una orden y devuelve su salida completa como texto.</summary>
    Task<string> ExecuteTextAsync(string serial, string command, CancellationToken cancellation = default);

    /// <summary>Copia un archivo al móvil, con permiso de lectura para todos.</summary>
    Task PushAsync(string serial, Stream content, string remotePath, CancellationToken cancellation = default);

    /// <summary>Une un puerto libre de este PC con un destino del móvil. Devuelve el puerto.</summary>
    Task<int> ForwardAsync(string serial, string remote, CancellationToken cancellation = default);

    Task RemoveForwardAsync(string serial, int localPort, CancellationToken cancellation = default);
}
