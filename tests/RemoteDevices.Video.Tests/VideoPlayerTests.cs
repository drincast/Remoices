using RemoteDevices.Core.Media;
using RemoteDevices.Simulation;

namespace RemoteDevices.Video.Tests;

public sealed class VideoPlayerTests
{
    [Fact]
    public async Task Delivers_every_picture_until_the_video_ends()
    {
        var sink = new CountingSink();

        await VideoPlayer.PlayAsync(new RecordedSource(Recording.Landscape), sink, new PlaybackMeter(), null, TestContext.Current.CancellationToken);

        Assert.Equal(Recording.Landscape.Frames.Count, sink.Count);
    }

    [Fact]
    public async Task Stops_when_it_is_cancelled()
    {
        using var stop = new CancellationTokenSource();
        var sink = new CountingSink { After = (3, stop.Cancel) };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => VideoPlayer.PlayAsync(new RecordedSource(Recording.Portrait), sink, new PlaybackMeter(), null, stop.Token));

        Assert.Equal(3, sink.Count);
    }

    private sealed class CountingSink : IPictureSink
    {
        public int Count { get; private set; }

        public (int Count, Action Run)? After { get; init; }

        public void Show(in YuvPicture picture)
        {
            Count++;
            if (After is { } after && after.Count == Count)
            {
                after.Run();
            }
        }
    }

    private sealed class RecordedSource(Recording recording) : IVideoSource
    {
        private readonly IEnumerator<VideoPacket> _packets = VideoDecoderTests.Packets(recording).GetEnumerator();

        public VideoCodec Codec => VideoCodec.H264;

        public ValueTask<VideoPacket?> ReadAsync(CancellationToken cancellation = default)
        {
            cancellation.ThrowIfCancellationRequested();
            return ValueTask.FromResult<VideoPacket?>(_packets.MoveNext() ? _packets.Current : null);
        }

        public ValueTask DisposeAsync()
        {
            _packets.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
