using Microsoft.Extensions.Logging.Abstractions;
using RemoteDevices.Adb;
using RemoteDevices.Core.Media;
using RemoteDevices.Simulation;

namespace RemoteDevices.Scrcpy.Tests;

/// <summary>
/// Ciclo de vida del video. Corre contra el servidor adb simulado y contra el adb real; en los dos casos
/// el móvil y su programa de scrcpy son simulados.
/// </summary>
public abstract class ScrcpyContract : IDisposable
{
    private readonly string _serverFile = Path.GetTempFileName();

    protected ScrcpyContract()
    {
        File.WriteAllText(_serverFile, "programa");
        Phone.Video.StartDelay = TimeSpan.FromMilliseconds(250);
        Phone.Video.FrameInterval = TimeSpan.FromMilliseconds(2);
    }

    protected static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    protected FakePhone Phone { get; } = new("SIMULADO01");

    protected abstract AdbClient Adb { get; }

    protected abstract string Serial { get; }

    public void Dispose()
    {
        File.Delete(_serverFile);
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task Receives_the_screen_of_the_phone()
    {
        await using ScrcpySession session = await StartAsync();

        Assert.Equal(VideoCodec.H264, session.Codec);
        Assert.Equal(Phone.Model, session.DeviceName);
        VideoPacket first = (await session.ReadAsync(Cancellation))!.Value;
        Assert.True(first.IsKeyFrame);
        Assert.Equal([.. Recording.Portrait.Config, .. Recording.Portrait.Frames[0].Data], first.Data.ToArray());
        TimeSpan previous = first.Time;
        for (int i = 1; i < 60; i++)
        {
            VideoPacket packet = (await session.ReadAsync(Cancellation))!.Value;
            Assert.Equal(Recording.Portrait.Frames[i].Data, packet.Data.ToArray());
            Assert.True(packet.Time > previous);
            previous = packet.Time;
        }
    }

    [Fact]
    public async Task Asks_for_the_requested_quality()
    {
        var options = new ScrcpyOptions { MaxSize = 1280, MaxFps = 30, BitRate = 4_000_000 };
        await using ScrcpySession session = await StartAsync(options);

        string command = Phone.Commands.Last();
        Assert.EndsWith("video_codec=h264 max_size=1280 max_fps=30 video_bit_rate=4000000", command, StringComparison.Ordinal);
        Assert.Contains("audio=false control=false", command, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Leaves_nothing_running_on_the_phone()
    {
        ScrcpySession session = await StartAsync();
        await session.ReadAsync(Cancellation);
        Assert.Equal(1, Phone.Video.Sessions);

        await session.DisposeAsync();

        Assert.Equal(0, Phone.Video.Sessions);
        Assert.Empty(Phone.Files);
    }

    [Fact]
    public async Task Ends_when_the_phone_stops_sending()
    {
        await using ScrcpySession session = await StartAsync();
        await session.ReadAsync(Cancellation);

        await Phone.Video.Crash.CancelAsync();

        while (await session.ReadAsync(Cancellation) is not null)
        {
        }
    }

    [Fact]
    public async Task Ends_when_the_cable_is_unplugged()
    {
        await using ScrcpySession session = await StartAsync();
        await session.ReadAsync(Cancellation);

        await UnplugAsync();

        while (await session.ReadAsync(Cancellation) is not null)
        {
        }
    }

    [Fact]
    public async Task Explains_why_the_video_could_not_start()
    {
        Phone.Video.EncoderError = "Could not create default video encoder for h264";

        ScrcpyException error = await Assert.ThrowsAsync<ScrcpyException>(() => StartAsync());

        Assert.Equal(Phone.Video.EncoderError, error.Message);
        Assert.Equal(0, Phone.Video.Sessions);
    }

    [Fact]
    public async Task Can_be_cancelled_while_it_starts()
    {
        Phone.Video.StartDelay = TimeSpan.FromSeconds(30);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        stop.CancelAfter(300);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => StartAsync(cancellation: stop.Token));
    }

    protected Task<ScrcpySession> StartAsync(ScrcpyOptions? options = null, CancellationToken? cancellation = null) =>
        new ScrcpyConnector(Adb, NullLogger.Instance, _serverFile)
            .StartAsync(Serial, options ?? new ScrcpyOptions(), cancellation ?? Cancellation);

    protected abstract Task UnplugAsync();
}
