using System.Runtime.InteropServices;
using RemoteDevices.Agent.Linux.Native;
using RemoteDevices.Link.Messages.Screen;

namespace RemoteDevices.Agent.Linux.PipeWire;

/// <summary>Lee el puntero que viene al lado de cada imagen.</summary>
internal static unsafe class CursorReading
{
    private const uint Rgba = 11;
    private const uint Bgra = 12;

    /// <param name="content">Lo que mandó el escritorio.</param>
    /// <param name="size">Cuántos bytes son.</param>
    /// <param name="shape">El dibujo nuevo, o null si es el de antes.</param>
    /// <returns>Dónde está, o null si no se ve en esta pantalla.</returns>
    public static (int X, int Y)? Read(byte* content, uint size, out CursorShape? shape)
    {
        shape = null;
        if (size < sizeof(PipeWireLibrary.CursorMeta))
        {
            return null;
        }

        var cursor = (PipeWireLibrary.CursorMeta*)content;
        if (cursor->Id == 0)
        {
            return null;
        }

        if (cursor->BitmapOffset >= sizeof(PipeWireLibrary.CursorMeta) && cursor->BitmapOffset + (ulong)sizeof(PipeWireLibrary.BitmapMeta) <= size)
        {
            shape = ReadShape(content + cursor->BitmapOffset, size - cursor->BitmapOffset, cursor->HotX, cursor->HotY);
        }

        return (cursor->X, cursor->Y);
    }

    private static CursorShape? ReadShape(byte* content, uint size, int hotX, int hotY)
    {
        var bitmap = (PipeWireLibrary.BitmapMeta*)content;
        (int width, int height) = (bitmap->Width, bitmap->Height);
        if (bitmap->Offset == 0 || bitmap->Format is not (Rgba or Bgra)
            || width is < 1 or > CursorShape.MaximumSide || height is < 1 or > CursorShape.MaximumSide
            || bitmap->Stride < width * 4 || bitmap->Offset + ((ulong)bitmap->Stride * (ulong)height) > size)
        {
            return null;
        }

        var pixels = new byte[width * height * 4];
        Span<uint> colors = MemoryMarshal.Cast<byte, uint>(pixels.AsSpan());
        for (int row = 0; row < height; row++)
        {
            var line = new ReadOnlySpan<uint>(content + bitmap->Offset + ((long)row * bitmap->Stride), width);
            for (int column = 0; column < width; column++)
            {
                uint color = line[column];
                colors[(row * width) + column] = bitmap->Format == Bgra
                    ? color
                    : (color & 0xFF00FF00) | ((color & 0xFF) << 16) | ((color >> 16) & 0xFF);
            }
        }

        return new CursorShape(width, height, Math.Clamp(hotX, 0, width - 1), Math.Clamp(hotY, 0, height - 1), pixels);
    }
}
