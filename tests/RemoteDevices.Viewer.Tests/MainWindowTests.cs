using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.VisualTree;
using RemoteDevices.Adb;
using RemoteDevices.Android.Devices;
using RemoteDevices.Core;
using RemoteDevices.Simulation;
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

    [AvaloniaFact]
    public async Task Draws_the_capture_with_its_colors_and_orientation()
    {
        MainWindow window = Open();
        _monitor.Show(MonitorStatus.Running, new AndroidDevice("A1", AdbDeviceState.Online));
        ScreenViewModel screen = ((MainWindowViewModel)window.DataContext!).Screen;

        await screen.CaptureCommand.ExecuteAsync(null);
        window.UpdateLayout();

        Image picture = window.GetVisualDescendants().OfType<Image>().Single(i => i.Name == "Picture");
        using WriteableBitmap frame = window.CaptureRenderedFrame()!;
        Rect area = new(picture.TranslatePoint(default, window)!.Value, picture.Bounds.Size);
        Assert.Equal(0.5, area.Width / area.Height, 0.02);
        Assert.Equal(TestPattern.TopLeft, PixelAt(frame, area, 0.25, 0.25));
        Assert.Equal(TestPattern.TopRight, PixelAt(frame, area, 0.75, 0.25));
        Assert.Equal(TestPattern.BottomLeft, PixelAt(frame, area, 0.25, 0.75));
        Assert.Equal(TestPattern.BottomRight, PixelAt(frame, area, 0.75, 0.75));
        window.Close();
    }

    private static int PixelAt(WriteableBitmap frame, Rect area, double x, double y)
    {
        using ILockedFramebuffer buffer = frame.Lock();
        int offset = ((int)(area.Y + (area.Height * y)) * buffer.RowBytes) + ((int)(area.X + (area.Width * x)) * 4);
        int value = Marshal.ReadInt32(buffer.Address, offset);
        return buffer.Format == PixelFormat.Rgba8888
            ? ((value & 0xFF) << 16) | (value & 0xFF00) | ((value >> 16) & 0xFF)
            : value & 0xFFFFFF;
    }

    private static string[] VisibleTexts(Window window) =>
        [.. window.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && t.Text is not null).Select(t => t.Text!)];

    private MainWindow Open()
    {
        var setup = new AdbSetupViewModel(new StubInstaller(), null, _monitor.RetryNow);
        var window = new MainWindow
        {
            DataContext = new MainWindowViewModel(
                new DeviceListViewModel(_monitor, setup, action => action()),
                new ScreenViewModel(new StubScreenshots { Png = TestPattern.Png(540, 1080) }, new StubSaver(), TimeProvider.System)),
        };
        window.Show();
        return window;
    }
}
