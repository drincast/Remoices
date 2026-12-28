namespace RemoteDevices.Core.Media;

/// <summary>De dónde sale el video. Hoy es un móvil por USB; mañana puede ser otro equipo u otra red.</summary>
public interface IVideoSource : IAsyncDisposable
{
    VideoCodec Codec { get; }

    /// <summary>Espera el siguiente paquete. Devuelve null cuando el video termina.</summary>
    ValueTask<VideoPacket?> ReadAsync(CancellationToken cancellation = default);
}

/// <summary>Un fotograma comprimido.</summary>
/// <param name="Data">Solo es válido hasta la siguiente lectura: el búfer se reutiliza.</param>
/// <param name="Time">Momento del fotograma según el reloj del origen.</param>
/// <param name="IsKeyFrame">Se puede mostrar sin conocer los anteriores.</param>
public readonly record struct VideoPacket(ReadOnlyMemory<byte> Data, TimeSpan Time, bool IsKeyFrame)
{
    /// <summary>Tamaño de la imagen, en píxeles.</summary>
    public (int Width, int Height) Size { get; init; }
}
