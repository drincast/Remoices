namespace RemoteDevices.Core.Media;

/// <summary>De dónde sale el sonido: AAC, en dos canales.</summary>
public interface IAudioSource
{
    /// <summary>Espera el siguiente paquete. Devuelve null cuando el sonido termina.</summary>
    ValueTask<AudioPacket?> ReadAsync(CancellationToken cancellation = default);
}

/// <summary>Unas centésimas de segundo de sonido comprimido.</summary>
/// <param name="Data">Solo es válido hasta la siguiente lectura: el búfer se reutiliza.</param>
/// <param name="Time">Momento en que sonó, con el mismo reloj que el video.</param>
/// <param name="IsConfig">No trae sonido: describe el formato de lo que sigue (AudioSpecificConfig).</param>
public readonly record struct AudioPacket(ReadOnlyMemory<byte> Data, TimeSpan Time, bool IsConfig);

/// <summary>Quien quiere los paquetes tal como llegan, por ejemplo para grabarlos. Debe copiar lo que guarde.</summary>
public interface IPacketSink
{
    void Add(in VideoPacket packet);

    void Add(in AudioPacket packet);
}
