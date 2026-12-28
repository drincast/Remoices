using CommunityToolkit.Mvvm.ComponentModel;
using RemoteDevices.Core;

namespace RemoteDevices.Viewer.ViewModels;

public sealed class MainWindowViewModel : ObservableObject
{
    public MainWindowViewModel(DeviceListViewModel devices, ScreenViewModel screen)
    {
        ArgumentNullException.ThrowIfNull(devices);
        ArgumentNullException.ThrowIfNull(screen);
        Devices = devices;
        Screen = screen;
        devices.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(DeviceListViewModel.Selected))
            {
                screen.Device = devices.Selected;
            }
        };
    }

    public string Title { get; } = $"{ProductInfo.Name} {ProductInfo.Version}";

    public DeviceListViewModel Devices { get; }

    public ScreenViewModel Screen { get; }
}
