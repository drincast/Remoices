using RemoteDevices.Core.Media;

namespace RemoteDevices.Video.Tests;

public sealed class PlaybackMeterTests
{
    private readonly PlaybackMeter _meter;
    private TimeSpan _now = TimeSpan.FromSeconds(100);

    public PlaybackMeterTests() => _meter = new PlaybackMeter(() => _now);

    [Fact]
    public void Summarizes_what_happened_since_the_last_reading()
    {
        for (int i = 0; i < 10; i++)
        {
            Receive(i, 12_500);
            Advance(5);
            _meter.Decoded(TimeSpan.FromMilliseconds(4));
            if (i % 2 == 0)
            {
                _meter.Drawn(864, 1920, TimeSpan.FromSeconds(i));
            }

            Advance(45);
        }

        PlaybackStats stats = _meter.Take(); // medio segundo

        Assert.Equal((864, 1920), (stats.Width, stats.Height));
        Assert.Equal(20, stats.ReceivedPerSecond, 0.001);
        Assert.Equal(10, stats.FramesPerSecond, 0.001);
        Assert.Equal(2, stats.MegabitsPerSecond, 0.001);
        Assert.Equal(TimeSpan.FromMilliseconds(4), stats.Decoding);
        Assert.Equal(TimeSpan.FromMilliseconds(5), stats.PcDelay);
    }

    [Fact]
    public void Compares_the_drawing_with_the_time_of_the_phone()
    {
        Receive(40, 1);
        Advance(30);

        _meter.Drawn(1, 1, TimeSpan.FromSeconds(40));

        Assert.Equal(TimeSpan.FromSeconds(60.03), _meter.Take().Age);
    }

    [Fact]
    public void Starts_again_after_each_reading()
    {
        Receive(1, 1000);
        _meter.Drawn(540, 1200, TimeSpan.FromSeconds(1));
        _meter.Take();
        Advance(1000);

        PlaybackStats stats = _meter.Take();

        Assert.Equal(new PlaybackStats(540, 1200, 0, 0, 0, null, null, null), stats);
    }

    [Fact]
    public void Ignores_the_delay_of_a_picture_it_never_saw_arrive()
    {
        _meter.Drawn(540, 1200, TimeSpan.Zero);

        Assert.Null(_meter.Take().PcDelay);
    }

    private void Advance(int milliseconds) => _now += TimeSpan.FromMilliseconds(milliseconds);

    private void Receive(int second, int bytes) =>
        _meter.Received(new VideoPacket(new byte[bytes], TimeSpan.FromSeconds(second), false));
}
