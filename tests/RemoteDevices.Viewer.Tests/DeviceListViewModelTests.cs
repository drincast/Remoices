using RemoteDevices.Adb;
using RemoteDevices.Android.Devices;
using RemoteDevices.Viewer.Text;
using RemoteDevices.Viewer.ViewModels;

namespace RemoteDevices.Viewer.Tests;

public sealed class DeviceListViewModelTests : IDisposable
{
    private static readonly AndroidDevice First = new("A1", AdbDeviceState.Online) { Model = "Uno", AndroidVersion = "13" };
    private static readonly AndroidDevice Second = new("B2", AdbDeviceState.Online) { Model = "Dos" };

    private readonly StubMonitor _monitor = new();
    private readonly WirelessViewModel _wireless = new(new StubWireless());
    private readonly DeviceListViewModel _list;

    public DeviceListViewModelTests() =>
        _list = new DeviceListViewModel(
            _monitor, new AdbSetupViewModel(new StubInstaller(), null, () => { }), _wireless, action => action());

    public void Dispose() => _wireless.Dispose();

    [Fact]
    public void Selects_the_phone_that_joins_by_wifi_while_its_panel_is_open()
    {
        AndroidDevice joined = First with { Serial = "192.0.2.1:5555", Model = "Wi-Fi" };
        _monitor.Show(MonitorStatus.Running, First, Second);
        _wireless.OpenCommand.Execute(null);

        _monitor.Show(MonitorStatus.Running, First, Second, joined with { State = AdbDeviceState.Offline });
        Assert.True(_wireless.IsOpen);
        _monitor.Show(MonitorStatus.Running, First, Second, joined);

        Assert.Equal("Wi-Fi", _list.Selected?.Name);
        Assert.False(_wireless.IsOpen);
    }

    [Fact]
    public void Selects_the_first_phone_that_can_be_used()
    {
        _monitor.Show(MonitorStatus.Running, First with { State = AdbDeviceState.Unauthorized }, Second);

        Assert.Equal("Dos", _list.Selected?.Name);
        Assert.Null(_list.Message);
    }

    [Fact]
    public void Keeps_the_selection_when_the_list_changes()
    {
        _monitor.Show(MonitorStatus.Running, First, Second);
        _list.Selected = _list.Items[1];

        _monitor.Show(MonitorStatus.Running, First with { State = AdbDeviceState.Offline }, Second);

        Assert.Equal("Dos", _list.Selected?.Name);
    }

    [Fact]
    public void Updates_a_phone_without_replacing_it()
    {
        _monitor.Show(MonitorStatus.Running, First with { State = AdbDeviceState.Unauthorized });
        DeviceViewModel phone = _list.Items[0];

        _monitor.Show(MonitorStatus.Running, First);

        Assert.Same(phone, _list.Items[0]);
        Assert.True(phone.IsReady);
    }

    [Fact]
    public void Explains_an_empty_list()
    {
        Assert.Equal(UiText.Searching, _list.Message);

        _monitor.Show(MonitorStatus.Running, First);
        _monitor.Show(MonitorStatus.Running);

        Assert.Equal(UiText.NoDevices, _list.Message);
        Assert.Null(_list.Selected);
    }

    [Fact]
    public void Shows_the_reason_when_adb_fails()
    {
        _monitor.Fail("motivo");

        Assert.Contains("motivo", _list.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Offers_adb_only_while_it_is_missing()
    {
        _monitor.Show(MonitorStatus.AdbNotFound);
        Assert.True(_list.NeedsAdb);
        Assert.Null(_list.Message);

        _monitor.Show(MonitorStatus.Running, First);
        Assert.False(_list.NeedsAdb);
    }

    [Theory]
    [InlineData(AdbDeviceState.Unauthorized)]
    [InlineData(AdbDeviceState.Offline)]
    [InlineData(AdbDeviceState.NoPermissions)]
    [InlineData(AdbDeviceState.Other)]
    public void Tells_what_to_do_when_a_phone_is_not_ready(AdbDeviceState state)
    {
        _monitor.Show(MonitorStatus.Running, First with { State = state });

        Assert.False(_list.Items[0].IsReady);
        Assert.NotEmpty(_list.Items[0].Help);
    }
}
