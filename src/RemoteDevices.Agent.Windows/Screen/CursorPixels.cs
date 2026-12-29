using System.Runtime.InteropServices;

namespace RemoteDevices.Agent.Windows.Screen;

/// <summary>
/// Pasa los punteros de Windows a píxeles con transparencia. Los antiguos no la tienen: usan dos máscaras, y algunos invierten lo
/// que haya debajo. Como eso no se puede enviar, lo invertido sale en negro con borde blanco, que se ve sobre cualquier fondo.
/// </summary>
internal static class CursorPixels
{
    private const uint Rgb = 0x00FFFFFF;
    private const uint Black = 0xFF000000;
    private const uint White = 0xFFFFFFFF;

    /// <summary>Un puntero de color. Si sus píxeles no traen transparencia, la dice la máscara.</summary>
    public static byte[] FromColor(ReadOnlySpan<uint> color, ReadOnlySpan<uint> mask, int width, int height)
    {
        bool hasAlpha = false;
        foreach (uint pixel in color)
        {
            hasAlpha |= pixel >> 24 != 0;
        }

        var result = new uint[width * height];
        if (!hasAlpha)
        {
            return Combine(mask, color, result, width, height);
        }

        for (int index = 0; index < result.Length; index++)
        {
            result[index] = Premultiply(color[index]);
        }

        return ToBytes(result);
    }

    /// <summary>Un puntero de blanco y negro: una máscara dice qué tapa y la otra qué invierte.</summary>
    public static byte[] FromMasks(ReadOnlySpan<uint> and, ReadOnlySpan<uint> xor, int width, int height) =>
        Combine(and, xor, new uint[width * height], width, height);

    private static byte[] Combine(ReadOnlySpan<uint> and, ReadOnlySpan<uint> xor, uint[] result, int width, int height)
    {
        var inverts = new bool[result.Length];
        for (int index = 0; index < result.Length; index++)
        {
            bool shows = (and[index] & Rgb) != 0;
            uint color = xor[index] & Rgb;
            inverts[index] = shows && color != 0;
            result[index] = shows ? (inverts[index] ? Black : 0) : Black | color;
        }

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if (result[(y * width) + x] == 0 && TouchesInverted(inverts, x, y, width, height))
                {
                    result[(y * width) + x] = White;
                }
            }
        }

        return ToBytes(result);
    }

    private static bool TouchesInverted(bool[] inverts, int x, int y, int width, int height)
    {
        for (int row = Math.Max(0, y - 1); row <= Math.Min(height - 1, y + 1); row++)
        {
            for (int column = Math.Max(0, x - 1); column <= Math.Min(width - 1, x + 1); column++)
            {
                if (inverts[(row * width) + column])
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static uint Premultiply(uint pixel)
    {
        uint alpha = pixel >> 24;
        uint Scale(int shift) => ((((pixel >> shift) & 0xFF) * alpha) + 127) / 255 << shift;
        return alpha << 24 | Scale(16) | Scale(8) | Scale(0);
    }

    private static byte[] ToBytes(uint[] pixels) => MemoryMarshal.AsBytes(pixels.AsSpan()).ToArray();
}
