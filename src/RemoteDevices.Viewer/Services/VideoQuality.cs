using System.Text.Json.Serialization;
using RemoteDevices.Scrcpy;

namespace RemoteDevices.Viewer.Services;

/// <summary>Calidad del video que elige la persona.</summary>
/// <param name="MaxSize">Lado más largo en píxeles. Cero es el tamaño real de la pantalla.</param>
[method: JsonConstructor]
public sealed record VideoQuality(int MaxSize = 1920, int FramesPerSecond = 60, int Megabits = 8)
{
    // Para SettingsFile: los valores normales son los de arriba.
    public VideoQuality()
        : this(1920)
    {
    }

    public ScrcpyOptions ToOptions() =>
        new() { MaxSize = MaxSize, MaxFps = FramesPerSecond, BitRate = Megabits * 1_000_000 };
}
