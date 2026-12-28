using RemoteDevices.Core.Media;

namespace RemoteDevices.Video.Sound;

/// <summary>Lee el sonido, lo decodifica y lo manda al altavoz.</summary>
public static class SoundPlayer
{
    /// <summary>Termina cuando se acaba el sonido o se cancela.</summary>
    /// <param name="source">De dónde viene el sonido.</param>
    /// <param name="open">Abre el altavoz. Se llama cuando llega el primer paquete.</param>
    /// <param name="failed">Se llama si no se puede oír. Los paquetes se siguen leyendo, porque pueden estar grabándose.</param>
    /// <param name="copy">Recibe también los paquetes comprimidos.</param>
    /// <param name="cancellation">Detiene la reproducción.</param>
    public static async Task PlayAsync(
        IAudioSource source,
        Func<ISoundOutput> open,
        Action<string> failed,
        IPacketSink? copy = null,
        CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(open);
        ArgumentNullException.ThrowIfNull(failed);
        AacDecoder? decoder = null;
        ISoundOutput? output = null;
        try
        {
            while (await source.ReadAsync(cancellation).ConfigureAwait(false) is { } packet)
            {
                copy?.Add(packet);
                try
                {
                    if (packet.IsConfig)
                    {
                        decoder?.Dispose();
                        decoder = null;
                        decoder = new AacDecoder(packet.Data.Span);
                        output ??= open();
                    }
                    else if (decoder is not null && output is not null && decoder.Decode(packet.Data.Span) is { Length: > 0 } samples)
                    {
                        output.Play(samples, packet.Time);
                    }
                }
                catch (VideoException error)
                {
                    failed(error.Message);
                }
            }
        }
        finally
        {
            decoder?.Dispose();
            output?.Dispose();
        }
    }
}
