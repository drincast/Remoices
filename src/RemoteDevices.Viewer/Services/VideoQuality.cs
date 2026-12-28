using System.Text.Json;
using System.Text.Json.Serialization;
using RemoteDevices.Scrcpy;

namespace RemoteDevices.Viewer.Services;

/// <summary>Calidad del video que elige la persona.</summary>
/// <param name="MaxSize">Lado más largo en píxeles. Cero es el tamaño real de la pantalla.</param>
public sealed record VideoQuality(int MaxSize = 1920, int FramesPerSecond = 60, int Megabits = 8)
{
    public ScrcpyOptions ToOptions() =>
        new() { MaxSize = MaxSize, MaxFps = FramesPerSecond, BitRate = Megabits * 1_000_000 };
}

public interface IQualityStore
{
    VideoQuality Load();

    void Save(VideoQuality quality);
}

/// <summary>Recuerda la calidad entre una sesión y otra. Si el archivo falla, la app sigue con la normal.</summary>
public sealed class QualityFile(string path) : IQualityStore
{
    public VideoQuality Load()
    {
        try
        {
            return JsonSerializer.Deserialize(File.ReadAllBytes(path), QualityJson.Default.VideoQuality) ?? new VideoQuality();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return new VideoQuality();
        }
    }

    public void Save(VideoQuality quality)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, JsonSerializer.SerializeToUtf8Bytes(quality, QualityJson.Default.VideoQuality));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Solo se pierde la comodidad de no volver a elegir.
        }
    }
}

[JsonSerializable(typeof(VideoQuality))]
internal sealed partial class QualityJson : JsonSerializerContext;
