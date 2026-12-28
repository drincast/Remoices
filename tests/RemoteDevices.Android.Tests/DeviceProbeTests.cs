using RemoteDevices.Adb;
using RemoteDevices.Android.Diagnostics;
using RemoteDevices.Core.Diagnostics;
using RemoteDevices.Simulation;

namespace RemoteDevices.Android.Tests;

public sealed class DeviceProbeTests : IAsyncDisposable
{
    private readonly FakeAdbServer _server = new();
    private readonly FakePhone _phone = new("A1");
    private readonly DeviceProbe _probe;

    public DeviceProbeTests()
    {
        _server.Plug(_phone);
        _probe = new DeviceProbe(new AdbClient(new AdbEndpoint("127.0.0.1", _server.Port)));
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public ValueTask DisposeAsync() => _server.DisposeAsync();

    [Fact]
    public async Task Finds_the_difference_between_the_clocks()
    {
        ClockOffset clock = (await _probe.ReadClockAsync("A1", Cancellation))!.Value;

        TimeSpan real = PcClock.Now - _phone.Uptime;
        TimeSpan rounding = TimeSpan.FromMilliseconds(1); // el móvil dice la hora en milisegundos enteros
        Assert.InRange(real, clock.Lowest - rounding, clock.Highest + rounding);
    }

    [Fact]
    public async Task Reads_the_work_and_the_temperature()
    {
        DeviceCounters first = (await _probe.ReadCountersAsync("A1", Cancellation))!.Value;
        await Task.Delay(100, Cancellation);
        DeviceCounters second = (await _probe.ReadCountersAsync("A1", Cancellation))!.Value;

        Assert.Equal(31.5, second.Temperature);
        Assert.Equal(25, second.CpuPercentSince(first)!.Value, 3.0);
        Assert.Null(first.CpuPercentSince(first));
    }

    [Theory]
    [InlineData("")]
    [InlineData("cat: /proc/stat: Permission denied\n  temperature: 300\n")]
    [InlineData("cpu  1 2 3\n")]
    public void Says_nothing_when_the_phone_does_not_allow_it(string output) => Assert.Null(DeviceCounters.Parse(output));

    [Fact]
    public void Counts_only_the_line_of_the_whole_processor()
    {
        // user nice system idle iowait irq softirq steal guest guest_nice
        const string Output = "cpu  100 10 50 800 20 5 5 10 7 3\r\ncpu0 1 1 1 1 1 1 1 1 1 1\r\n  AC powered: false\r\n  temperature: 287\r\n";

        Assert.Equal(new DeviceCounters(180, 1000, 28.7), DeviceCounters.Parse(Output));
    }

    [Fact]
    public void Combining_measurements_reduces_the_error()
    {
        ClockOffset combined = Offset(0, 100).Combine(Offset(60, 180));

        Assert.Equal(Offset(60, 100), combined);
        Assert.Equal(TimeSpan.FromMilliseconds(80), combined.Middle);
        Assert.Equal(TimeSpan.FromMilliseconds(20), combined.Error);
    }

    [Fact]
    public void Keeps_the_most_precise_of_two_measurements_that_disagree() =>
        Assert.Equal(Offset(0, 10), Offset(0, 10).Combine(Offset(50, 90)));

    private static ClockOffset Offset(int lowest, int highest) =>
        new(TimeSpan.FromMilliseconds(lowest), TimeSpan.FromMilliseconds(highest));
}
