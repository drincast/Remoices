using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Remoices.Link.Messages.Screen;
using Remoices.Viewer.Toolkit;

namespace Remoices.Viewer.Video;

/// <summary>El puntero del otro PC. Los cambios llegan desde el hilo de la red y se dibujan en el de la ventana.</summary>
public sealed class RemoteCursor : IRemoteCursor
{
    private readonly Lock _gate = new();
    private CursorShape? _newShape;
    private CursorPosition _position;
    private bool _pending;
    private bool _closed;
    private CursorShape? _shape;
    private WriteableBitmap? _picture;

    /// <summary>
    /// El mismo dibujo como puntero de este PC. Mientras se maneja el otro se usa este, que se mueve sin esperar a la red.
    /// </summary>
    public Cursor? Local { get; private set; }

    /// <summary>Se movió o cambió de dibujo. Se avisa en el hilo de la ventana, una sola vez aunque haya varios cambios.</summary>
    public event EventHandler? Updated;

    public void Move(CursorPosition position)
    {
        lock (_gate)
        {
            _position = position;
            Announce();
        }
    }

    public void Change(CursorShape shape)
    {
        lock (_gate)
        {
            _newShape = shape;
            Announce();
        }
    }

    /// <summary>Lo dibuja en su sitio, con el mismo tamaño que tiene la imagen.</summary>
    public void Draw(DrawingContext context, Rect picture)
    {
        ArgumentNullException.ThrowIfNull(context);
        CursorPosition at;
        lock (_gate)
        {
            at = _position;
        }

        if (!at.IsVisible || _picture is null || _shape is null || picture.Width <= 0)
        {
            return;
        }

        double scale = picture.Width / at.ScreenWidth;
        var place = new Rect(
            picture.X + ((at.X - _shape.HotX) * scale),
            picture.Y + ((at.Y - _shape.HotY) * scale),
            _shape.Width * scale,
            _shape.Height * scale);
        using (context.PushClip(picture))
        {
            context.DrawImage(_picture, new Rect(_picture.Size), place);
        }
    }

    public void Dispose()
    {
        _closed = true;
        Local?.Dispose();
        _picture?.Dispose();
        (Local, _picture) = (null, null);
    }

    private void Announce()
    {
        if (!_pending)
        {
            _pending = true;
            Dispatcher.UIThread.Post(Refresh, DispatcherPriority.Render);
        }
    }

    private void Refresh()
    {
        CursorShape? shape;
        lock (_gate)
        {
            _pending = false;
            (shape, _newShape) = (_newShape, null);
        }

        if (_closed)
        {
            return;
        }

        if (shape is not null)
        {
            (Cursor? oldCursor, WriteableBitmap? oldPicture) = (Local, _picture);
            (_shape, _picture) = (shape, ToBitmap(shape));
            Local = new Cursor(_picture, new PixelPoint(shape.HotX, shape.HotY));
            Updated?.Invoke(this, EventArgs.Empty);
            oldCursor?.Dispose(); // nadie lo usa ya: la ventana acaba de cambiarlo
            oldPicture?.Dispose();
            return;
        }

        Updated?.Invoke(this, EventArgs.Empty);
    }

    private static WriteableBitmap ToBitmap(CursorShape shape)
    {
        var bitmap = new WriteableBitmap(
            new PixelSize(shape.Width, shape.Height), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        using ILockedFramebuffer target = bitmap.Lock();
        byte[] pixels = shape.Pixels.ToArray();
        for (int row = 0; row < shape.Height; row++)
        {
            Marshal.Copy(pixels, row * shape.Width * 4, target.Address + (row * target.RowBytes), shape.Width * 4);
        }

        return bitmap;
    }
}
