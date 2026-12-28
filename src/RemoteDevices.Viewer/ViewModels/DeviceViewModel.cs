using CommunityToolkit.Mvvm.ComponentModel;
using RemoteDevices.Adb;
using RemoteDevices.Android.Devices;
using RemoteDevices.Viewer.Text;

namespace RemoteDevices.Viewer.ViewModels;

/// <summary>Un móvil de la lista. Se conserva mientras siga conectado, aunque cambie su estado.</summary>
public sealed partial class DeviceViewModel(AndroidDevice device) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Name), nameof(Version), nameof(State), nameof(Help), nameof(IsReady), nameof(IsWireless))]
    public partial AndroidDevice Device { get; set; } = device;

    public string Serial => Device.Serial;

    public string Name => Device.DisplayName;

    public string? Version => Device.AndroidVersion is { } version ? UiText.AndroidVersion(version) : null;

    public string State => UiText.DeviceState(Device.State);

    public string Help => UiText.DeviceHelp(Device.State);

    public bool IsWireless => Device.IsWireless;

    public bool IsReady => Device.State == AdbDeviceState.Online;
}
