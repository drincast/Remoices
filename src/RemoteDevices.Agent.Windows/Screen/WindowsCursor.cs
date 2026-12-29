using System.Runtime.CompilerServices;
using RemoteDevices.Agent.Core.Screen;
using RemoteDevices.Agent.Windows.Native;
using RemoteDevices.Link.Messages.Screen;

namespace RemoteDevices.Agent.Windows.Screen;

/// <summary>Lee el puntero de Windows.</summary>
internal sealed unsafe class WindowsCursor(Monitor monitor) : ICursorReader
{
    private nint _last;

    public void Read(out CursorPosition position, out CursorShape? shape)
    {
        shape = null;
        var info = new CursorInfo { Size = (uint)Unsafe.SizeOf<CursorInfo>() };
        if (Display.GetCursorInfo(ref info) == 0)
        {
            // En una pantalla protegida Windows no lo dice.
            position = new CursorPosition(false, 0, 0, monitor.Width, monitor.Height);
            return;
        }

        (int x, int y) = (info.X - monitor.Left, info.Y - monitor.Top);
        bool inside = x >= 0 && y >= 0 && x < monitor.Width && y < monitor.Height;
        position = new CursorPosition(
            inside && (info.Flags & CursorInfo.Showing) != 0 && info.Cursor != 0, x, y, monitor.Width, monitor.Height);
        if (info.Cursor != 0 && info.Cursor != _last)
        {
            _last = info.Cursor;
            shape = ReadShape(info.Cursor);
        }
    }

    private static CursorShape? ReadShape(nint cursor)
    {
        if (Display.GetIconInfo(cursor, out IconInfo icon) == 0)
        {
            return null;
        }

        try
        {
            if (Display.GetObject(icon.Mask, Unsafe.SizeOf<Bitmap>(), out Bitmap mask) == 0)
            {
                return null;
            }

            bool hasColor = icon.Color != 0;
            (int width, int height) = (mask.Width, hasColor ? mask.Height : mask.Height / 2);
            if (width is < 1 or > CursorShape.MaximumSide || height is < 1 or > CursorShape.MaximumSide)
            {
                return null;
            }

            uint[] masks = Bits(icon.Mask, width, mask.Height);
            byte[] pixels = hasColor
                ? CursorPixels.FromColor(Bits(icon.Color, width, height), masks, width, height)
                : CursorPixels.FromMasks(masks.AsSpan(0, width * height), masks.AsSpan(width * height), width, height);
            return new CursorShape(width, height, Math.Clamp(icon.HotX, 0, width - 1), Math.Clamp(icon.HotY, 0, height - 1), pixels);
        }
        finally
        {
            Gdi32.DeleteObject(icon.Mask);
            Gdi32.DeleteObject(icon.Color);
        }
    }

    private static uint[] Bits(nint bitmap, int width, int height)
    {
        var pixels = new uint[width * height];
        BitmapInfo info = BitmapInfo.Bgra(width, height);
        nint screen = Display.GetDC(0);
        fixed (uint* target = pixels)
        {
            Display.GetDIBits(screen, bitmap, 0, (uint)height, (byte*)target, ref info, 0);
        }

        Display.ReleaseDC(0, screen);
        return pixels;
    }
}
