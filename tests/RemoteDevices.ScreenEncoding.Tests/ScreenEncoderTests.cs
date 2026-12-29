using RemoteDevices.Core.Media;
using RemoteDevices.Video;

namespace RemoteDevices.ScreenEncoding.Tests;

public sealed unsafe class ScreenEncoderTests
{
    private const int Width = 640;
    private const int Height = 400;

    private readonly byte[] _screen = new byte[Width * Height * 4];

    [Fact]
    public void The_viewer_decodes_what_the_agent_encodes()
    {
        using var decoder = new VideoDecoder(VideoCodec.H264);
        using var picture = new I420Buffer(Width, Height);
        using var encoder = new ScreenEncoder(Width, Height, qp: 24, threads: 2);
        for (int frame = 0; frame < 10; frame++)
        {
            Paint(frame * 20);
            EncodedPicture encoded = Encode(encoder, picture);
            Assert.Equal(frame == 0, encoded.IsKeyFrame);

            decoder.Send(new VideoPacket(encoded.Data.ToArray(), TimeSpan.FromMilliseconds(frame), encoded.IsKeyFrame));

            // Sale enseguida, sin esperar a la siguiente: si no, la imagen llegaría siempre una tarde.
            Assert.True(decoder.TryReceive(out YuvPicture shown));
            Assert.Equal((Width, Height), (shown.Width, shown.Height));
            Assert.Equal(YuvMatrix.Bt709, shown.Matrix);
            Assert.False(shown.FullRange);
            Assert.True(Difference(picture, shown.Planes) < 2, "La imagen decodificada no se parece a la original.");
        }
    }

    [Fact]
    public void A_worse_quality_weighs_less_and_needs_no_key_frame()
    {
        new Random(7).NextBytes(_screen);
        using var picture = new I420Buffer(Width, Height);
        using var encoder = new ScreenEncoder(Width, Height, qp: 24, threads: 1);
        Encode(encoder, picture);
        new Random(8).NextBytes(_screen);
        int good = Encode(encoder, picture).Data.Length;

        encoder.SetQp(39);
        new Random(9).NextBytes(_screen);
        EncodedPicture bad = Encode(encoder, picture);

        Assert.False(bad.IsKeyFrame);
        Assert.True(bad.Data.Length < good / 2, $"{bad.Data.Length} frente a {good}");
    }

    [Fact]
    public void A_key_frame_can_be_asked_for()
    {
        using var picture = new I420Buffer(Width, Height);
        using var encoder = new ScreenEncoder(Width, Height, qp: 24, threads: 1);
        Encode(encoder, picture);

        Assert.True(Encode(encoder, picture, keyFrame: true).IsKeyFrame);
    }

    [Fact]
    public void Huge_screens_do_not_fit()
    {
        Assert.True(ScreenEncoder.Fits(3840, 2160));
        Assert.False(ScreenEncoder.Fits(7680, 4320));
    }

    private EncodedPicture Encode(ScreenEncoder encoder, I420Buffer picture, bool keyFrame = false)
    {
        fixed (byte* source = _screen)
        {
            BgraToI420.Convert(source, Width * 4, picture, half: false);
        }

        return encoder.Encode(picture, keyFrame);
    }

    /// <summary>Fondo con degradado y un cuadro rojo que se mueve.</summary>
    private void Paint(int left)
    {
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                bool inside = x >= left && x < left + 80 && y is >= 100 and < 180;
                Span<byte> pixel = _screen.AsSpan(((y * Width) + x) * 4, 4);
                (pixel[0], pixel[1], pixel[2]) = inside ? ((byte)20, (byte)20, (byte)220) : ((byte)(x / 3), (byte)(y / 2), (byte)90);
            }
        }
    }

    private static double Difference(I420Buffer original, YuvPlanes shown)
    {
        long total = 0;
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                total += Math.Abs(original.Y[(y * original.YStride) + x] - shown.Y[(y * shown.YStride) + x]);
            }
        }

        return total / (double)(Width * Height);
    }
}
