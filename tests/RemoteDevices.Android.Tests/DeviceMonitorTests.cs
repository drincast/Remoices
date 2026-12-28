using System.Threading.Channels;
using Microsoft.Extensions.Logging.Abstractions;
using RemoteDevices.Adb;
using RemoteDevices.Adb.Setup;
using RemoteDevices.Android.Devices;
using RemoteDevices.Simulation;

namespace RemoteDevices.Android.Tests;

public sealed class DeviceMonitorTests : IAsyncDisposable
{
    private readonly Channel<DeviceSnapshot> _snapshots = Channel.CreateUnbounded<DeviceSnapshot>();
    private readonly FakeAdbServer _server = new();
    private readonly StubStarter _starter = new();
    private readonly DeviceMonitor _monitor;

    public DeviceMonitorTests()
    {
        var client = new AdbClient(new AdbEndpoint("127.0.0.1", _server.Port));
        _monitor = new DeviceMonitor(client, _starter, NullLogger.Instance, TimeSpan.FromMilliseconds(50));
        _monitor.Changed += (_, snapshot) => _snapshots.Writer.TryWrite(snapshot);
    }

    public async ValueTask DisposeAsync()
    {
        await _monitor.DisposeAsync();
        await _server.DisposeAsync();
    }

    [Fact]
    public async Task Describes_a_connected_phone()
    {
        _server.Plug(new FakePhone("A1") { Manufacturer = "samsung", Model = "SM-A525F" });
        _monitor.Start();

        DeviceSnapshot snapshot = await WaitForAsync(s => s.Devices.Count == 1);

        AndroidDevice device = snapshot.Devices[0];
        Assert.Equal("Samsung SM-A525F", device.DisplayName);
        Assert.Equal("13", device.AndroidVersion);
        Assert.Equal(33, device.ApiLevel);
    }

    [Fact]
    public async Task Follows_the_permission_and_the_disconnection()
    {
        var phone = new FakePhone("A1") { State = FakePhoneState.Unauthorized };
        _server.Plug(phone);
        _monitor.Start();
        await WaitForAsync(s => s.Devices is [{ State: AdbDeviceState.Unauthorized, AndroidVersion: null }]);

        phone.State = FakePhoneState.Online;
        await WaitForAsync(s => s.Devices is [{ State: AdbDeviceState.Online, AndroidVersion: "13" }]);

        _server.Unplug(phone);
        await WaitForAsync(s => s is { Status: MonitorStatus.Running, Devices.Count: 0 });
    }

    [Fact]
    public async Task Lists_several_phones()
    {
        _server.Plug(new FakePhone("A1"));
        _server.Plug(new FakePhone("B2") { State = FakePhoneState.Offline });
        _monitor.Start();

        DeviceSnapshot snapshot = await WaitForAsync(s => s.Devices.Count == 2);

        Assert.Equal([AdbDeviceState.Online, AdbDeviceState.Offline], snapshot.Devices.Select(d => d.State));
    }

    [Fact]
    public async Task Accepts_two_phones_with_the_same_serial_number()
    {
        _server.Plug(new FakePhone("0123456789ABCDEF"));
        _server.Plug(new FakePhone("0123456789ABCDEF"));
        _monitor.Start();

        DeviceSnapshot snapshot = await WaitForAsync(s => s.Status == MonitorStatus.Running);

        Assert.Equal(2, snapshot.Devices.Count);
    }

    [Fact]
    public async Task Recovers_after_adb_is_installed()
    {
        _starter.Error = new AdbNotFoundException();
        _server.Plug(new FakePhone("A1"));
        _monitor.Start();
        await WaitForAsync(s => s.Status == MonitorStatus.AdbNotFound);

        _starter.Error = null;
        _monitor.RetryNow();

        await WaitForAsync(s => s.Devices.Count == 1);
    }

    [Fact]
    public async Task Keeps_retrying_when_adb_fails()
    {
        _starter.Error = new AdbException("motivo");
        _monitor.Start();
        Assert.Equal("motivo", (await WaitForAsync(s => s.Status == MonitorStatus.Failed)).Error);

        _starter.Error = null;

        await WaitForAsync(s => s.Status == MonitorStatus.Running);
    }

    private async Task<DeviceSnapshot> WaitForAsync(Func<DeviceSnapshot, bool> condition)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        while (true)
        {
            DeviceSnapshot snapshot = await _snapshots.Reader.ReadAsync(timeout.Token);
            if (condition(snapshot))
            {
                return snapshot;
            }
        }
    }

    private sealed class StubStarter : IAdbServerStarter
    {
        public Exception? Error { get; set; }

        public Task EnsureStartedAsync(CancellationToken cancellation = default) =>
            Error is null ? Task.CompletedTask : Task.FromException(Error);
    }
}
