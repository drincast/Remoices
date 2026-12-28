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
    public static async Task PlayAsync(IVideoSource source, IPictureSink sink, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(sink);
        using var decoder = new VideoDecoder(source.Codec);
        while (await source.ReadAsync(cancellation).ConfigureAwait(false) is { } packet)
        {
            decoder.Send(packet);
            while (decoder.TryReceive(out YuvPicture picture))
            {
                sink.Show(picture);
            }
        }
    }
}
