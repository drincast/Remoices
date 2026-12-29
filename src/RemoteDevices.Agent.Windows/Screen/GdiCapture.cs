using RemoteDevices.Agent.Core.Screen;
using RemoteDevices.Agent.Windows.Native;
using RemoteDevices.Link.Messages.Screen;

namespace RemoteDevices.Agent.Windows.Screen;

/// <summary>
/// Copia la pantalla con GDI, que funciona en todas partes. No avisa de los cambios: hay que copiar cada vez y comparar.
/// </summary>
internal sealed class GdiCapture : IScreenCapture
{
    private const long QuietAfter = 3000;

    private static readonly TimeSpan Often = TimeSpan.FromMilliseconds(40);

    // Copiar y comparar gasta aunque no pase nada, así que una pantalla quieta se mira menos veces.
    private static readonly TimeSpan Rarely = TimeSpan.FromMilliseconds(120);

    private readonly Monitor _monitor;
    private readonly nint _screen;
    private readonly nint _memory;
    private readonly nint[] _bitmaps = new nint[2];
    private readonly nint[] _bits = new nint[2];
    private readonly nint _original;
    private int _current;
    private bool _hasPicture;
    private long _lastChange;

    public GdiCapture(Monitor monitor)
    {
        _monitor = monitor;
        _screen = Display.GetDC(0);
        _memory = Display.CreateCompatibleDC(_screen);
        BitmapInfo info = BitmapInfo.Bgra(monitor.Width, monitor.Height);
        for (int index = 0; index < 2; index++)
        {
            _bitmaps[index] = Display.CreateDIBSection(_screen, info, 0, out _bits[index], 0, 0);
        }

        if (_memory == 0 || _bits.Contains(0))
        {
            Dispose();
            throw new ScreenUnavailableException("GDI no pudo reservar la memoria de la pantalla.");
        }

        _original = Display.SelectObject(_memory, _bitmaps[0]);
        Cursor = new WindowsCursor(monitor);
    }

    public int Width => _monitor.Width;

    public int Height => _monitor.Height;

    public ICursorReader? Cursor { get; }

    public bool TryCapture(TimeSpan wait, out ScreenPixels pixels)
    {
        long deadline = Environment.TickCount64 + (long)wait.TotalMilliseconds;
        while (true)
        {
            if (Copy())
            {
                _lastChange = Environment.TickCount64;
                pixels = new ScreenPixels(_bits[_current], Width * 4);
                return true;
            }

            TimeSpan pause = Environment.TickCount64 - _lastChange < QuietAfter ? Often : Rarely;
            if (Environment.TickCount64 >= deadline)
            {
                pixels = default;
                return false;
            }

            Thread.Sleep(pause);
        }
    }

    public void Dispose()
    {
        if (_original != 0)
        {
            Display.SelectObject(_memory, _original);
        }

        foreach (nint bitmap in _bitmaps)
        {
            Gdi32.DeleteObject(bitmap);
        }

        Display.DeleteDC(_memory);
        Display.ReleaseDC(0, _screen);
    }

    /// <summary>Copia sobre el dibujo que no es el último mostrado. Si salió distinto, pasa a ser el último.</summary>
    private unsafe bool Copy()
    {
        WindowsScreens.ThrowIfProtected();
        int next = 1 - _current;
        Display.SelectObject(_memory, _bitmaps[next]);
        if (Display.BitBlt(_memory, 0, 0, Width, Height, _screen, _monitor.Left, _monitor.Top, Display.SourceCopy) == 0)
        {
            throw new ScreenUnavailableException("GDI no pudo copiar la pantalla.");
        }

        Display.GdiFlush();
        int length = Width * Height * 4;
        if (_hasPicture && new ReadOnlySpan<byte>((void*)_bits[next], length).SequenceEqual(new ReadOnlySpan<byte>((void*)_bits[_current], length)))
        {
            ThrowIfMoved();
            return false;
        }

        (_current, _hasPicture) = (next, true);
        ThrowIfMoved();
        return true;
    }

    private void ThrowIfMoved()
    {
        if (!Monitors.List().Contains(_monitor))
        {
            throw new ScreenUnavailableException(ScreenState.Showing, "Cambió el tamaño o el lugar de la pantalla.");
        }
    }
}
