using System.Runtime.Intrinsics.X86;

namespace RemoteDevices.ScreenEncoding.Tests;

public sealed unsafe class BgraToI420Tests
{
    [Theory]
    [InlineData(0, 0, 0, 16, 128, 128)]
    [InlineData(255, 255, 255, 235, 128, 128)]
    [InlineData(255, 0, 0, 63, 102, 240)]
    [InlineData(0, 255, 0, 173, 42, 26)]
    [InlineData(0, 0, 255, 32, 240, 118)]
    public void Uses_the_bt709_colors_that_the_viewer_expects(byte red, byte green, byte blue, int luma, int u, int v)
    {
        byte[] screen = [.. Enumerable.Repeat<byte[]>([blue, green, red, 0], 64 * 4).SelectMany(pixel => pixel)];
        using var picture = new I420Buffer(64, 4);

        fixed (byte* source = screen)
        {
            BgraToI420.Convert(source, 64 * 4, picture, half: false);
        }

        Assert.InRange(picture.Y[0], luma - 1, luma + 1);
        Assert.InRange(picture.Y[(picture.YStride * 3) + 63], luma - 1, luma + 1);
        Assert.InRange(picture.U[0], u - 1, u + 1);
        Assert.InRange(picture.V[picture.ChromaStride + 31], v - 1, v + 1);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(66)]
    [InlineData(1366)]
    public void The_fast_path_gives_the_same_as_the_simple_one(int width)
    {
        Assert.SkipUnless(Avx2.IsSupported, "Este procesador no tiene AVX2.");
        byte[] rows = new byte[width * 16];
        new Random(width).NextBytes(rows);
        byte[] fast = new byte[width * 4];
        byte[] simple = new byte[width * 4];
        fixed (byte* source = rows, a = fast, b = simple)
        {
            BgraToI420.Luma(source, a, width);
            BgraToI420.Luma(source, b, width, simd: false);
            Assert.Equal(simple, fast);

            BgraToI420.Chroma(source, source + (width * 4), a, a + width, width / 2);
            BgraToI420.Chroma(source, source + (width * 4), b, b + width, width / 2, simd: false);
            Assert.Equal(simple, fast);

            BgraToI420.Halve(source, source + (width * 8), a, width);
            BgraToI420.Halve(source, source + (width * 8), b, width, simd: false);
            Assert.Equal(simple, fast);
        }
    }

    [Fact]
    public void Half_size_averages_each_square_of_four_pixels()
    {
        // Cuadros de un píxel: a la mitad queda gris parejo.
        const int Side = 64;
        byte[] screen = new byte[Side * Side * 4];
        for (int index = 0; index < Side * Side; index++)
        {
            byte value = (byte)((index + (index / Side)) % 2 == 0 ? 0 : 200);
            screen.AsSpan(index * 4, 4).Fill(value);
        }

        using var picture = new I420Buffer(Side / 2, Side / 2);
        fixed (byte* source = screen)
        {
            BgraToI420.Convert(source, Side * 4, picture, half: true);
        }

        int gray = 16 + (int)Math.Round(100 * 219 / 255.0);
        Assert.All(new ReadOnlySpan<byte>(picture.Y, Side / 2).ToArray(), luma => Assert.InRange(luma, gray - 1, gray + 1));
        Assert.InRange(picture.U[0], 127, 129);
    }
}
