using RemoteDevices.Core.Diagnostics;
using RemoteDevices.Core.Media;

namespace RemoteDevices.Video;

/// <summary>Quien recibe las imágenes ya decodificadas: una ventana, un archivo o una prueba.</summary>
public interface IPictureSink
{
    /// <summary>La memoria de la imagen solo es válida durante la llamada.</summary>
    void Show(in YuvPicture picture);
}

/// <summary>Lee el video, lo decodifica y entrega cada imagen en cuanto está lista.</summary>
public static class VideoPlayer
{
    /// <summary>Termina cuando se acaba el video o se cancela.</summary>
    /// <param name="source">De dónde viene el video.</param>
    /// <param name="sink">Quién recibe las imágenes.</param>
    /// <param name="meter">Lleva la cuenta de los paquetes y del tiempo de decodificación.</param>
    /// <param name="copy">Recibe también los paquetes comprimidos, para grabarlos.</param>
    /// <param name="cancellation">Detiene la reproducción.</param>
    public static async Task PlayAsync(
        IVideoSource source, IPictureSink sink, PlaybackMeter meter, IPacketSink? copy = null, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentNullException.ThrowIfNull(meter);
        using var decoder = new VideoDecoder(source.Codec);
        while (await source.ReadAsync(cancellation).ConfigureAwait(false) is { } packet)
        {
            meter.Received(packet);
            copy?.Add(packet);
            TimeSpan start = PcClock.Now;
            decoder.Send(packet);
            while (decoder.TryReceive(out YuvPicture picture))
            {
                sink.Show(picture);
                meter.Decoded(PcClock.Now - start);
            }
        }
    }
}
