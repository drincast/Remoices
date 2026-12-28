using Avalonia.Headless.XUnit;
using RemoteDevices.Core;
using RemoteDevices.Viewer.ViewModels;
using RemoteDevices.Viewer.Views;

namespace RemoteDevices.Viewer.Tests;

public sealed class MainWindowTests
{
    [AvaloniaFact]
    public void Shows_the_product_name_in_the_title()
    {
        var window = new MainWindow { DataContext = new MainWindowViewModel() };

        window.Show();

        Assert.StartsWith(ProductInfo.Name, window.Title, StringComparison.Ordinal);
        window.Close();
    }
}
