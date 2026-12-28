namespace RemoteDevices.Video.Tests;

public sealed unsafe class BgraConverterTests
{
    /// <summary>Compara con la fórmula exacta de cada norma, con todo tipo de colores y anchos.</summary>
    [Theory]
    [InlineData(YuvMatrix.Bt601, false, 64)]
    [InlineData(YuvMatrix.Bt601, true, 64)]
    [InlineData(YuvMatrix.Bt709, false, 64)]
    [InlineData(YuvMatrix.Bt709, true, 64)]
    [InlineData(YuvMatrix.Bt709, false, 1)]
    [InlineData(YuvMatrix.Bt709, false, 15)]
    [InlineData(YuvMatrix.Bt709, false, 17)]
    [InlineData(YuvMatrix.Bt709, false, 540)]
    public void Matches_the_exact_formula(YuvMatrix matrix, bool fullRange, int width)
    {
        const int Height = 63;
        int half = (width + 1) / 2;
        var random = new Random(7);
        byte[] luma = new byte[width * Height];
        byte[] blue = new byte[half * 32];
        byte[] red = new byte[half * 32];
        random.NextBytes(luma);
        random.NextBytes(blue);
        random.NextBytes(red);
        int stride = (width * 4) + 12;
        byte[] pixels = new byte[stride * Height];
        fixed (byte* y = luma, u = blue, v = red, target = pixels)
        {
            var planes = new YuvPlanes(y, u, v, width, half, half);
            BgraConverter.Convert(new YuvPicture(width, Height, planes, matrix, fullRange, default), target, stride);
        }

        for (int row = 0; row < Height; row++)
        {
            for (int x = 0; x < width; x++)
            {
                int chroma = ((row / 2) * half) + (x / 2);
                double[] expected = Exact(luma[(row * width) + x], blue[chroma], red[chroma], matrix, fullRange);
                Span<byte> actual = pixels.AsSpan((row * stride) + (x * 4), 4);
                Assert.Equal(255, actual[3]);
                for (int channel = 0; channel < 3; channel++)
                {
                    Assert.InRange(actual[channel] - expected[channel], -3, 3);
                }
            }

            // No escribe después del último píxel de la fila.
            Assert.All(pixels.AsSpan((row * stride) + (width * 4), 12).ToArray(), value => Assert.Equal(0, value));
        }
    }

    private static double[] Exact(int y, int u, int v, YuvMatrix matrix, bool fullRange)
    {
        (double kr, double kb) = matrix == YuvMatrix.Bt601 ? (0.299, 0.114) : (0.2126, 0.0722);
        double luma = fullRange ? y : Math.Max(y - 16, 0) * 255.0 / 219;
        double scale = fullRange ? 1 : 255.0 / 224;
        double pb = (u - 128) * scale * 2 * (1 - kb);
        double pr = (v - 128) * scale * 2 * (1 - kr);
        double red = luma + pr;
        double blue = luma + pb;
        double green = luma - ((kr * pr) + (kb * pb)) / (1 - kr - kb);
        return [Math.Clamp(blue, 0, 255), Math.Clamp(green, 0, 255), Math.Clamp(red, 0, 255)];
    }
}
