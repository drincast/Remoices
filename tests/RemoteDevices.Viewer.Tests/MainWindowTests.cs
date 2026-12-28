using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using RemoteDevices.Adb;
using RemoteDevices.Android.Devices;
using RemoteDevices.Core;
using RemoteDevices.Viewer.Text;
using RemoteDevices.Viewer.ViewModels;
using RemoteDevices.Viewer.Views;

namespace RemoteDevices.Viewer.Tests;

public sealed class MainWindowTests
{
    private readonly StubMonitor _monitor = new();

    [AvaloniaFact]
    public void Shows_the_product_name_in_the_title()
    {
        MainWindow window = Open();

        Assert.StartsWith(ProductInfo.Name, window.Title, StringComparison.Ordinal);
        window.Close();
    }

    [AvaloniaFact]
    public void Shows_model_version_and_permission_of_each_phone()
    {
        MainWindow window = Open();

        _monitor.Show(
            MonitorStatus.Running,
            new AndroidDevice("A1", AdbDeviceState.Online) { Manufacturer = "Acme", Model = "Uno", AndroidVersion = "13" },
            new AndroidDevice("B2", AdbDeviceState.Unauthorized) { Model = "Dos" });
        window.UpdateLayout();

        string[] texts = VisibleTexts(window);
        Assert.Contains("Acme Uno", texts);
        Assert.Contains("Android 13", texts);
        Assert.Contains("Dos", texts);
        Assert.Contains(UiText.DeviceState(AdbDeviceState.Unauthorized), texts);
        window.Close();
    }

    [AvaloniaFact]
    public void Shows_the_adb_panel_only_when_it_is_missing()
    {
        MainWindow window = Open();
        Assert.DoesNotContain(UiText.AdbSetupTitle, VisibleTexts(window));

        _monitor.Show(MonitorStatus.AdbNotFound);
        window.UpdateLayout();

        Assert.Contains(UiText.AdbSetupTitle, VisibleTexts(window));
        window.Close();
    }

    private static string[] VisibleTexts(Window window) =>
        [.. window.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && t.Text is not null).Select(t => t.Text!)];

    private MainWindow Open()
    {
        var setup = new AdbSetupViewModel(new StubInstaller(), null, _monitor.RetryNow);
        var window = new MainWindow
        {
            DataContext = new MainWindowViewModel(new DeviceListViewModel(_monitor, setup, action => action())),
        };
        window.Show();
        return window;
    }
}
