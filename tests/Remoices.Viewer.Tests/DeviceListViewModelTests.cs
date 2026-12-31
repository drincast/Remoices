using Remoices.Adb;
using Remoices.Android.Devices;
using Remoices.Viewer.Text;
using Remoices.Viewer.ViewModels;

namespace Remoices.Viewer.Tests;

public sealed class DeviceListViewModelTests : IDisposable
{
    private static readonly AndroidDevice First = new("A1", AdbDeviceState.Online) { Model = "Uno", AndroidVersion = "13" };
    private static readonly AndroidDevice Second = new("B2", AdbDeviceState.Online) { Model = "Dos" };

    private static readonly AndroidDevice Silent = new("emulator-5562", AdbDeviceState.Offline);
    private static readonly AndroidDevice Emulator = new("emulator-5554", AdbDeviceState.Online) { Model = "Emulado" };

    private readonly ManualClock _clock = new();
    private readonly StubMonitor _monitor = new();
    private readonly WirelessViewModel _wireless = new(new StubWireless());
    private readonly DeviceListViewModel _list;

    public DeviceListViewModelTests() =>
        _list = new DeviceListViewModel(
            _monitor, new AdbSetupViewModel(new StubInstaller(), null, () => { }), _wireless, action => action(), _clock);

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
    public void Groups_only_the_emulators_that_do_not_answer()
    {
        _monitor.Show(
            MonitorStatus.Running, Silent, Emulator, First with { State = AdbDeviceState.Offline }, new("emulator-5556", AdbDeviceState.Offline));

        Assert.Equal(["emulator-5554", "A1"], _list.Items.Select(i => i.Serial));
        Assert.Equal([5557, 5563], _list.SilentEmulators.Items.Select(i => i.Port));
        Assert.Equal(UiText.SilentEmulators(2), _list.SilentEmulators.Title);
        Assert.Contains("5563", _list.SilentEmulators.Items[1].Help, StringComparison.Ordinal);
        Assert.Equal("Emulado", _list.Selected?.Name);
    }

    [Fact]
    public void A_silent_emulator_is_not_a_phone()
    {
        _monitor.Show(MonitorStatus.Running, Silent);

        Assert.Null(_list.Selected);
        Assert.Equal(UiText.NoDevices, _list.Message);
        Assert.False(_list.SilentEmulators.IsEmpty);
    }

    /// <summary>Si un programa corta a adb, este lo quita de la lista y lo vuelve a probar un segundo después, una y otra vez.</summary>
    [Fact]
    public void The_group_does_not_blink_when_adb_retries()
    {
        _monitor.Show(MonitorStatus.Running, First, Silent);
        SilentEmulatorViewModel shown = _list.SilentEmulators.Items[0];
        int changes = 0;
        _list.SilentEmulators.Items.CollectionChanged += (_, _) => changes++;

        for (int i = 0; i < 10; i++)
        {
            _monitor.Show(MonitorStatus.Running, First);
            _clock.Advance(TimeSpan.FromSeconds(1));
            _monitor.Show(MonitorStatus.Running, First, Silent);
            _clock.Advance(TimeSpan.FromSeconds(1));
        }

        Assert.Equal(0, changes);
        Assert.Same(shown, Assert.Single(_list.SilentEmulators.Items));
    }

    [Fact]
    public void Forgets_a_silent_emulator_once_its_port_is_free()
    {
        _monitor.Show(MonitorStatus.Running, First, Silent);
        _monitor.Show(MonitorStatus.Running, First);

        _clock.Advance(SilentEmulatorsViewModel.Patience - TimeSpan.FromMilliseconds(1));
        Assert.False(_list.SilentEmulators.IsEmpty);

        // Otra lista igual no alarga la espera.
        _monitor.Show(MonitorStatus.Running, First);
        _clock.Advance(TimeSpan.FromMilliseconds(1));
        Assert.True(_list.SilentEmulators.IsEmpty);
    }

    [Fact]
    public void An_emulator_that_starts_to_answer_moves_up_at_once()
    {
        _monitor.Show(MonitorStatus.Running, Emulator with { State = AdbDeviceState.Offline });
        Assert.Empty(_list.Items);

        _monitor.Show(MonitorStatus.Running, Emulator);

        Assert.True(_list.SilentEmulators.IsEmpty);
        Assert.Equal("Emulado", _list.Selected?.Name);
    }

    [Fact]
    public void The_chosen_emulator_stays_in_place_until_another_is_chosen()
    {
        _monitor.Show(MonitorStatus.Running, First, Emulator);
        _list.Selected = _list.Items[1];

        _monitor.Show(MonitorStatus.Running, First, Emulator with { State = AdbDeviceState.Offline });
        Assert.Equal("Emulado", _list.Selected?.Name);
        Assert.True(_list.SilentEmulators.IsEmpty);

        _list.Selected = _list.Items[0];
        Assert.Equal("A1", Assert.Single(_list.Items).Serial);
        Assert.Equal("emulator-5554", Assert.Single(_list.SilentEmulators.Items).Serial);
    }

    [Fact]
    public void Empties_the_group_when_adb_fails()
    {
        _monitor.Show(MonitorStatus.Running, Silent);

        _monitor.Fail("motivo");

        Assert.True(_list.SilentEmulators.IsEmpty);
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
