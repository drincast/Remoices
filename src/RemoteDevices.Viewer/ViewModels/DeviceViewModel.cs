using RemoteDevices.Adb;
using RemoteDevices.Android.Devices;
using RemoteDevices.Viewer.Text;

namespace RemoteDevices.Viewer.ViewModels;

/// <summary>Un móvil de la lista. No cambia: si cambia el móvil, se crea otro.</summary>
public sealed class DeviceViewModel(AndroidDevice device)
{
    public AndroidDevice Device { get; } = device;

    public string Name => Device.DisplayName;

    public string? Version => Device.AndroidVersion is { } version ? UiText.AndroidVersion(version) : null;

    public string State => UiText.DeviceState(Device.State);

    public string Help => UiText.DeviceHelp(Device.State);

    public bool IsReady => Device.State == AdbDeviceState.Online;
}
