using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using RemoteDevices.Video;

namespace RemoteDevices.Viewer.Video;

/// <summary>
/// Guarda solo la última imagen del video. El decodificador la escribe desde su hilo y la ventana la dibuja
/// cuando puede: si va más lenta, se salta imágenes en vez de acumular retraso.
/// </summary>
public sealed class VideoSurface : IPictureSink, IDisposable
{
    private readonly Lock _gate = new();
    private WriteableBitmap? _bitmap;
    private PixelSize _announced;
    private bool _pending;
    private bool _closed;

    /// <summary>Hay una imagen nueva. Se avisa en el hilo de la ventana, una sola vez aunque lleguen varias.</summary>
    public event EventHandler? Updated;

    /// <summary>Tamaño de la última imagen anunciada; cero si aún no hay.</summary>
    public PixelSize Size => _announced;

    public unsafe void Show(in YuvPicture picture)
    {
        var size = new PixelSize(picture.Width, picture.Height);
        lock (_gate)
        {
            if (_closed)
            {
                return;
            }

            if (_bitmap?.PixelSize != size)
            {
                _bitmap?.Dispose();
                _bitmap = new WriteableBitmap(size, new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
            }

            using (ILockedFramebuffer pixels = _bitmap.Lock())
            {
                BgraConverter.Convert(picture, (byte*)pixels.Address, pixels.RowBytes);
            }

            if (_pending)
            {
                return;
            }

            _pending = true;
        }

        Dispatcher.UIThread.Post(Announce, DispatcherPriority.Render);
    }

    public void Draw(DrawingContext context, Rect target)
    {
        ArgumentNullException.ThrowIfNull(context);
        lock (_gate)
        {
            if (_bitmap is not null && !_closed)
            {
                context.DrawImage(_bitmap, new Rect(_bitmap.Size), target);
            }
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _closed = true;
            _bitmap?.Dispose();
        }
    }

    private void Announce()
    {
        lock (_gate)
        {
            _pending = false;
            if (_closed)
            {
                return;
            }

            _announced = _bitmap!.PixelSize;
        }

        Updated?.Invoke(this, EventArgs.Empty);
    }
}
