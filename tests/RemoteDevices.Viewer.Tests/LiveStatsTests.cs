using Avalonia.Headless.XUnit;
using Microsoft.Extensions.Logging.Abstractions;
using RemoteDevices.Adb;
using RemoteDevices.Android.Diagnostics;
using RemoteDevices.Core.Diagnostics;
using RemoteDevices.Core.Media;
using RemoteDevices.Video;
using RemoteDevices.Viewer.Services;
using RemoteDevices.Viewer.Text;
using RemoteDevices.Viewer.ViewModels;

namespace RemoteDevices.Viewer.Tests;

public sealed class LiveStatsTests
{
    private static readonly ClockOffset Clock = new(TimeSpan.FromMilliseconds(996), TimeSpan.FromMilliseconds(1004));

    [Theory]
    [InlineData(1050, 50)]
    [InlineData(1000, 0)]
    [InlineData(998, 0)] // dentro del error de la medida: no hay retrasos negativos
    [InlineData(990, null)] // la imagen no puede verse antes de capturarse
    [InlineData(100_000, null)]
    public void Subtracts_the_difference_between_clocks(int age, int? expected)
    {
        Delay? delay = Delay.From(TimeSpan.FromMilliseconds(age), Clock);

        Assert.Equal(expected, (int?)delay?.Middle.TotalMilliseconds);
    }

    [Fact]
    public void Leaves_out_what_the_phone_does_not_say()
    {
        var video = new PlaybackStats(864, 1920, 58, 60, 7.9, null, TimeSpan.FromMilliseconds(12), null);

        string text = UiText.Reading(new LiveReading(video, null, new ProcessLoad(3, 210), null, null));

        Assert.StartsWith("864×1920", text, StringComparison.Ordinal);
        Assert.Contains("2 por segundo sin dibujar", text, StringComparison.Ordinal);
        Assert.Contains("retraso en el PC 12 ms", text, StringComparison.Ordinal);
        Assert.DoesNotContain("móvil", text, StringComparison.Ordinal);
        Assert.DoesNotContain("°C", text, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task Keeps_measuring_when_the_phone_does_not_answer()
    {
        var meter = new PlaybackMeter();
        var stats = new LiveStatsViewModel(
            new StubProbe { Error = new AdbException("motivo") }, NullLogger.Instance, TimeSpan.FromMilliseconds(10));
        using var stop = new CancellationTokenSource();
        Task running = stats.RunAsync("A1", new VideoQuality(), meter, stop.Token);
        Assert.Equal(UiText.Measuring, stats.Text);

        meter.Received(new VideoPacket(new byte[1000], TimeSpan.FromSeconds(1), true));
        meter.Drawn(540, 1200, TimeSpan.FromSeconds(1));
        await Eventually.TrueAsync(() => stats.Latest is not null);
        LiveReading first = stats.Latest!;
        await Eventually.TrueAsync(() => stats.Latest != first);

        Assert.Null(first.Delay);
        Assert.Equal(540, first.Video.Width);
        await stop.CancelAsync();
        await running;
    }
}
