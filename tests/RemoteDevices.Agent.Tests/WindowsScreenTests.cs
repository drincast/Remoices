using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using RemoteDevices.Agent.Windows.Native;
using RemoteDevices.Agent.Windows.Screen;

#pragma warning disable CA1416 // son cuentas y tamaños: no llaman a Windows

namespace RemoteDevices.Agent.Tests;

/// <summary>Lo de Windows que se puede comprobar sin Windows.</summary>
public sealed class WindowsScreenTests
{
    private const uint On = 0x00FFFFFF;

    [Fact]
    public void Applies_the_transparency_of_modern_cursors()
    {
        uint[] result = Colors(CursorPixels.FromColor([0x80FF8000, 0x00FFFFFF, 0xFF102030, 0], [0, 0, 0, 0], 2, 2));

        Assert.Equal([0x80804000, 0u, 0xFF102030, 0u], result);
    }

    [Fact]
    public void Takes_the_transparency_from_the_mask_when_the_color_has_none()
    {
        uint[] result = Colors(CursorPixels.FromColor([0x00FF0000, 0, 0x00FF0000, 0], [0, On, 0, On], 2, 2));

        Assert.Equal([0xFFFF0000, 0u, 0xFFFF0000, 0u], result);
    }

    [Fact]
    public void Black_and_white_cursors_keep_their_colors()
    {
        uint[] result = Colors(CursorPixels.FromMasks([0, 0, On], [0, On, 0], 3, 1));

        Assert.Equal([0xFF000000, 0xFFFFFFFF, 0u], result);
    }

    [Fact]
    public void What_inverts_the_background_turns_black_with_a_white_edge()
    {
        // La barra que sale al escribir: una columna que invierte.
        uint[] and = [.. Enumerable.Repeat(On, 15)];
        uint[] xor = [0, 0, On, 0, 0, 0, 0, On, 0, 0, 0, 0, On, 0, 0];

        uint[] result = Colors(CursorPixels.FromMasks(and, xor, 5, 3));

        for (int row = 0; row < 3; row++)
        {
            Assert.Equal([0u, 0xFFFFFFFF, 0xFF000000, 0xFFFFFFFF, 0u], result[(row * 5)..((row + 1) * 5)]);
        }
    }

    [Fact]
    public void Structures_measure_the_same_as_in_windows()
    {
        // Medidos al compilar las cabeceras de Windows de MinGW para 64 bits.
        Assert.Equal(104, Unsafe.SizeOf<MonitorInfo>());
        Assert.Equal(24, Unsafe.SizeOf<CursorInfo>());
        Assert.Equal(32, Unsafe.SizeOf<IconInfo>());
        Assert.Equal(40, Unsafe.SizeOf<BitmapInfo>());
        Assert.Equal(32, Unsafe.SizeOf<Bitmap>());
        Assert.Equal(96, Unsafe.SizeOf<OutputDescription>());
        Assert.Equal(36, Unsafe.SizeOf<DuplicationDescription>());
        Assert.Equal(48, Unsafe.SizeOf<DuplicatedFrame>());
        Assert.Equal(44, Unsafe.SizeOf<TextureDescription>());
        Assert.Equal(16, Unsafe.SizeOf<MappedTexture>());
    }

    private static uint[] Colors(byte[] pixels) => MemoryMarshal.Cast<byte, uint>(pixels).ToArray();
}
