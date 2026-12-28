using RemoteDevices.Core.Media;
using RemoteDevices.Simulation;

namespace RemoteDevices.Video.Tests;

public sealed class VideoDecoderTests
{
    [Fact]
    public void Shows_each_frame_as_soon_as_it_arrives()
    {
        using var decoder = new VideoDecoder(VideoCodec.H264);

        foreach (VideoPacket packet in Packets(Recording.Portrait))
        {
            Assert.True(decoder.Send(packet));
            Assert.True(decoder.TryReceive(out YuvPicture picture));
            Assert.Equal((540, 1200), (picture.Width, picture.Height));
            Assert.Equal(packet.Time, picture.Time);
            Assert.False(decoder.TryReceive(out _));
        }
    }

    [Fact]
    public void Keeps_colors_and_orientation_when_the_phone_rotates()
    {
        using var decoder = new VideoDecoder(VideoCodec.H264);

        foreach (Recording screen in new[] { Recording.Portrait, Recording.Landscape, Recording.Portrait })
        {
            decoder.Send(Packets(screen).First());
            Assert.True(decoder.TryReceive(out YuvPicture picture));

            Assert.Equal((screen.Width, screen.Height), (picture.Width, picture.Height));
            AssertPattern(Pixels.From(picture));
        }
    }

    [Fact]
    public void Recovers_after_a_damaged_packet()
    {
        using var decoder = new VideoDecoder(VideoCodec.H264);
        byte[] noise = new byte[500];
        new Random(3).NextBytes(noise);

        decoder.Send(new VideoPacket(noise, default, IsKeyFrame: false));
        while (decoder.TryReceive(out _))
        {
        }

        decoder.Send(Packets(Recording.Portrait).First());
        Assert.True(decoder.TryReceive(out _));
    }

    [Theory]
    [InlineData(VideoCodec.H265)]
    [InlineData(VideoCodec.Av1)]
    public void Knows_the_other_formats(VideoCodec codec) => new VideoDecoder(codec).Dispose();

    internal static IEnumerable<VideoPacket> Packets(Recording recording)
    {
        for (int i = 0; i < recording.Frames.Count; i++)
        {
            RecordedFrame frame = recording.Frames[i];
            byte[] data = i == 0 ? [.. recording.Config, .. frame.Data] : frame.Data;
            yield return new VideoPacket(data, TimeSpan.FromMicroseconds(i * 16_667), frame.IsKeyFrame);
        }
    }

    /// <summary>Cada esquina tiene el color de <see cref="TestPattern"/>.</summary>
    internal static void AssertPattern(Pixels pixels)
    {
        AssertColor(TestPattern.TopLeft, pixels.At(0.1, 0.1));
        AssertColor(TestPattern.TopRight, pixels.At(0.9, 0.1));
        AssertColor(TestPattern.BottomLeft, pixels.At(0.1, 0.9));
        AssertColor(TestPattern.BottomRight, pixels.At(0.9, 0.9));
    }

    // La compresión cambia un poco los colores.
    private static void AssertColor(int expected, int actual)
    {
        for (int shift = 0; shift <= 16; shift += 8)
        {
            Assert.InRange(((actual >> shift) & 0xFF) - ((expected >> shift) & 0xFF), -5, 5);
        }
    }
}
