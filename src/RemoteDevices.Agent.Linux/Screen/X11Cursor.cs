using System.Runtime.InteropServices;
using RemoteDevices.Agent.Core.Screen;
using RemoteDevices.Agent.Linux.Native;
using RemoteDevices.Link.Messages.Screen;

namespace RemoteDevices.Agent.Linux.Screen;

/// <summary>Lee el puntero de X11. El dibujo solo se pide cuando el servidor avisa de que cambió.</summary>
internal sealed unsafe class X11Cursor : ICursorReader, IDisposable
{
    private readonly XConnection _x;
    private readonly X11Monitor _monitor;
    private readonly int _cursorEvent;
    private bool _hasChanged = true;

    public X11Cursor(string? display, X11Monitor monitor)
    {
        (_x, _monitor) = (XConnection.Open(display), monitor);
        if (XExtensions.FixesQueryExtension(_x.Display, out int first, out _) == 0)
        {
            _x.Dispose();
            throw new ScreenUnavailableException("A este servidor X le falta la extensión del puntero.");
        }

        _cursorEvent = first + 1;
        XExtensions.FixesSelectCursorInput(_x.Display, _x.Root, XExtensions.DisplayCursorMask);
    }

    public void Read(out CursorPosition position, out CursorShape? shape)
    {
        while (X11.Pending(_x.Display) > 0)
        {
            X11.Event found;
            X11.NextEvent(_x.Display, &found);
            _hasChanged |= found.Type == _cursorEvent;
        }

        shape = _hasChanged ? ReadShape() : null;
        _hasChanged = false;
        X11.QueryPointer(_x.Display, _x.Root, out _, out _, out int x, out int y, out _, out _, out _);
        (x, y) = (x - _monitor.Left, y - _monitor.Top);
        bool inside = x >= 0 && y >= 0 && x < _monitor.Width && y < _monitor.Height;
        position = new CursorPosition(inside, x, y, _monitor.Width, _monitor.Height);
    }

    public void Dispose() => _x.Dispose();

    private CursorShape? ReadShape()
    {
        XExtensions.CursorImage* image = XExtensions.FixesGetCursorImage(_x.Display);
        if (image is null)
        {
            return null;
        }

        try
        {
            (int width, int height) = (image->Width, image->Height);
            if (width is < 1 or > CursorShape.MaximumSide || height is < 1 or > CursorShape.MaximumSide)
            {
                return null;
            }

            var pixels = new byte[width * height * 4];
            Span<uint> colors = MemoryMarshal.Cast<byte, uint>(pixels.AsSpan());
            for (int index = 0; index < colors.Length; index++)
            {
                colors[index] = (uint)image->Pixels[index];
            }

            return new CursorShape(width, height, Math.Min((int)image->HotX, width - 1), Math.Min((int)image->HotY, height - 1), pixels);
        }
        finally
        {
            X11.Free((nint)image);
        }
    }
}
