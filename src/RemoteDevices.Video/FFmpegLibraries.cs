using System.Runtime.InteropServices;
using FFmpeg.AutoGen;

namespace RemoteDevices.Video;

/// <summary>Carga las librerías de FFmpeg que acompañan a la app. Nunca usa las del sistema.</summary>
public static class FFmpegLibraries
{
    // Van en este orden porque cada una necesita las anteriores.
    private static readonly string[] _names = OperatingSystem.IsWindows()
        ? ["avutil-61.dll", "swresample-7.dll", "avcodec-63.dll"]
        : ["libavutil.so.61", "libswresample.so.7", "libavcodec.so.63"];

    private static readonly Lock _gate = new();
    private static string? _loadedFrom;

    /// <summary>Carpeta donde el paquete de la app deja sus librerías nativas.</summary>
    public static string DefaultFolder { get; } = Path.Combine(AppContext.BaseDirectory, "native");

    public static void Load(string folder)
    {
        lock (_gate)
        {
            if (_loadedFrom is not null)
            {
                return;
            }

            foreach (string name in _names)
            {
                string path = Path.Combine(folder, name);
                try
                {
                    NativeLibrary.Load(path);
                }
                catch (Exception error) when (error is DllNotFoundException or BadImageFormatException)
                {
                    throw new VideoException($"No se pudo cargar {path}.", error);
                }
            }

            ffmpeg.RootPath = folder;
            ffmpeg.av_log_set_level(ffmpeg.AV_LOG_FATAL);
            _loadedFrom = folder;
        }
    }
}
