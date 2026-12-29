using Remoices.Video;

namespace Remoices.Viewer.Toolkit;

/// <summary>
/// Lo que las pantallas necesitan de la librería que dibuja la ventana. Para cambiar de librería se escribe otra de estas,
/// además de los diálogos de <c>Services</c> y las vistas.
/// </summary>
public interface IUiToolkit
{
    /// <summary>Ejecuta algo en el hilo de la ventana, sin esperarlo.</summary>
    void Post(Action action);

    /// <param name="meter">Lleva la cuenta de las imágenes dibujadas.</param>
    IVideoSurface CreateSurface(PlaybackMeter meter);

    IRemoteCursor CreateCursor();

    /// <summary>Abre una captura. Devuelve la imagen de la propia librería, que solo entiende la vista.</summary>
    /// <exception cref="InvalidDataException">El archivo está dañado.</exception>
    IDisposable OpenImage(byte[] png);
}
