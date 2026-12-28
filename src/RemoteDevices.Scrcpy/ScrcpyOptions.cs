using System.Globalization;
using RemoteDevices.Core.Media;

namespace RemoteDevices.Scrcpy;

/// <summary>Cómo debe comprimir el móvil su pantalla.</summary>
public sealed record ScrcpyOptions
{
    /// <summary>Lado más largo del video, en píxeles. Cero lo deja en el tamaño real de la pantalla.</summary>
    public int MaxSize { get; init; } = 1920;

    public int MaxFps { get; init; } = 60;

    /// <summary>Bits por segundo que intenta usar el móvil.</summary>
    public int BitRate { get; init; } = 8_000_000;

    public VideoCodec Codec { get; init; } = VideoCodec.H264;

    /// <summary>Si el móvil avisa cada vez que se copia algo en él. Apagado, esos textos no salen del móvil.</summary>
    public bool ShareClipboard { get; init; }

    /// <summary>Trae el sonido del móvil, que mientras tanto queda en silencio. Necesita Android 11.</summary>
    public bool Sound { get; init; }

    internal string ToArguments()
    {
        string codec = Codec switch
        {
            VideoCodec.H264 => "h264",
            VideoCodec.H265 => "h265",
            _ => "av1",
        };
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{(Sound ? "audio=true audio_codec=aac audio_bit_rate=128000" : "audio=false")} clipboard_autosync={(ShareClipboard ? "true" : "false")} video_codec={codec} max_size={MaxSize} max_fps={MaxFps} video_bit_rate={BitRate}");
    }
}
