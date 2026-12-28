using CommunityToolkit.Mvvm.ComponentModel;
using RemoteDevices.Core;

namespace RemoteDevices.Viewer.ViewModels;

public sealed partial class MainWindowViewModel : ObservableObject
{
    public string Title { get; } = $"{ProductInfo.Name} {ProductInfo.Version}";
}
