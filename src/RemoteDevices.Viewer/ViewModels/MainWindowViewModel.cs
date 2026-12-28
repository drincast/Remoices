using CommunityToolkit.Mvvm.ComponentModel;
using RemoteDevices.Core;

namespace RemoteDevices.Viewer.ViewModels;

public sealed class MainWindowViewModel(DeviceListViewModel devices) : ObservableObject
{
    public string Title { get; } = $"{ProductInfo.Name} {ProductInfo.Version}";

    public DeviceListViewModel Devices { get; } = devices;
}
