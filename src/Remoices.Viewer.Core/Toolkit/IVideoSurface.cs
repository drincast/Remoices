using Remoices.Video;

namespace Remoices.Viewer.Toolkit;

/// <summary>Donde se dibuja un video. Recibe las imágenes desde cualquier hilo.</summary>
public interface IVideoSurface : IPictureSink, IDisposable
{
    /// <summary>Hay una imagen nueva. Se avisa en el hilo de la ventana, una sola vez aunque lleguen varias.</summary>
    event EventHandler? Updated;

    /// <summary>Ya se anunció alguna imagen.</summary>
    bool HasPicture { get; }
}
