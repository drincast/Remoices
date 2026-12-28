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
/// <remarks>
/// Avalonia no deja escribir en una imagen mientras la dibuja. Por eso se rotan varias: así un dibujado lento
/// nunca detiene al decodificador, que es lo que hacía crecer el retraso.
/// </remarks>
/// <param name="meter">Lleva la cuenta de las imágenes dibujadas.</param>
public sealed class VideoSurface(PlaybackMeter meter) : IPictureSink, IDisposable
{
    private readonly Lock _gate = new();
    private readonly Queue<WriteableBitmap> _free = new();
    private WriteableBitmap? _next; // lista y sin dibujar
    private WriteableBitmap? _front; // la que se ve
    private WriteableBitmap? _previous; // la anterior: el hilo de dibujo aún puede estar usándola
    private PixelSize _announced;
    private TimeSpan _nextTime;
    private bool _pending;
    private bool _closed;

    /// <summary>Hay una imagen nueva. Se avisa en el hilo de la ventana, una sola vez aunque lleguen varias.</summary>
    public event EventHandler? Updated;

    /// <summary>Tamaño de la última imagen anunciada; cero si aún no hay.</summary>
    public PixelSize Size => _announced;

    /// <summary>La imagen que se ve ahora.</summary>
    internal WriteableBitmap? Front => _front;

    public unsafe void Show(in YuvPicture picture)
    {
        WriteableBitmap target = Rent(new PixelSize(picture.Width, picture.Height));
        using (ILockedFramebuffer pixels = target.Lock())
        {
            BgraConverter.Convert(picture, (byte*)pixels.Address, pixels.RowBytes);
        }

        lock (_gate)
        {
            if (_closed)
            {
                target.Dispose();
                return;
            }

            Release(_next);
            (_next, _nextTime) = (target, picture.Time);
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
            if (_closed)
            {
                return;
            }

            // La ventana también se redibuja sin que haya imagen nueva; eso no cuenta.
            if (_next is not null)
            {
                Release(_previous);
                (_previous, _front, _next) = (_front, _next, null);
                meter.Drawn(_front.PixelSize.Width, _front.PixelSize.Height, _nextTime);
            }

            if (_front is not null)
            {
                context.DrawImage(_front, new Rect(_front.Size), target);
            }
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _closed = true;
            foreach (WriteableBitmap? bitmap in (WriteableBitmap?[])[_next, _front, _previous, .. _free])
            {
                bitmap?.Dispose();
            }

            _free.Clear();
        }
    }

    private WriteableBitmap Rent(PixelSize size)
    {
        lock (_gate)
        {
            while (_free.TryDequeue(out WriteableBitmap? bitmap))
            {
                if (bitmap.PixelSize == size)
                {
                    return bitmap;
                }

                bitmap.Dispose(); // el móvil giró
            }
        }

        return new WriteableBitmap(size, new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
    }

    private void Release(WriteableBitmap? bitmap)
    {
        if (bitmap is not null)
        {
            _free.Enqueue(bitmap);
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

            _announced = (_next ?? _front)!.PixelSize;
        }

        Updated?.Invoke(this, EventArgs.Empty);
    }
}
