using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.VisualTree;
using Microsoft.Extensions.Logging.Abstractions;
using Remoices.Adb;
using Remoices.Adb.Wireless;
using Remoices.Android.Devices;
using Remoices.Android.Diagnostics;
using Remoices.Core;
using Remoices.Scrcpy;
using Remoices.Simulation;
using Remoices.Video.Recorder;
using Remoices.Viewer.Services;
using Remoices.Viewer.Text;
using Remoices.Viewer.Video;
using Remoices.Viewer.ViewModels;
using Remoices.Viewer.Views;

namespace Remoices.Viewer.Tests;

public sealed class MainWindowTests : IDisposable
{
    private readonly StubMonitor _monitor = new();
    private readonly StubTransfers _transfers = new();
    private readonly StubWireless _connector = new();
    private readonly WirelessViewModel _wireless;

    private readonly StubPcs _pcs = new();

    public MainWindowTests() => _wireless = new WirelessViewModel(_connector, TimeSpan.FromMilliseconds(20));

    public void Dispose()
    {
        _wireless.Dispose();
        _pcs.Dispose();
    }

    [AvaloniaFact]
    public void Shows_either_the_phone_or_the_pc_that_was_chosen()
    {
        _pcs.Known.Trust(StubPcs.Peer("Portátil"));
        MainWindow window = Open();
        var view = (MainWindowViewModel)window.DataContext!;
        _monitor.Show(MonitorStatus.Running, new AndroidDevice("A1", AdbDeviceState.Online) { Model = "Uno" });
        Assert.True(view.ShowsPhone);

        view.Pcs.Selected = view.Pcs.Items[0];
        _monitor.Show(MonitorStatus.Running, new AndroidDevice("A1", AdbDeviceState.Online) { Model = "Uno", AndroidVersion = "13" });
        window.UpdateLayout();
        Assert.Null(view.Devices.Selected);
        Assert.True(Named<PcScreenView>(window).IsEffectivelyVisible);
        Assert.False(Named<ScreenView>(window).IsEffectivelyVisible);

        view.Devices.Selected = view.Devices.Items[0];
        window.UpdateLayout();
        Assert.Null(view.Pcs.Selected);
        Assert.True(Named<ScreenView>(window).IsEffectivelyVisible);
        Assert.False(Named<PcScreenView>(window).IsEffectivelyVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void Opens_only_one_panel_at_a_time()
    {
        MainWindow window = Open();
        Button wireless = Named<Button>(window, "WirelessButton");
        Button add = Named<Button>(window, "AddPcButton");

        wireless.Command!.Execute(null);
        add.Command!.Execute(null);
        window.UpdateLayout();
        Assert.False(_wireless.IsOpen);
        Assert.True(Named<AddPcView>(window).IsEffectivelyVisible);

        wireless.Command!.Execute(null);
        window.UpdateLayout();
        Assert.False(Named<AddPcView>(window).IsEffectivelyVisible);
        window.Close();
    }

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
    public void Folds_the_emulators_that_do_not_answer()
    {
        MainWindow window = Open();
        _monitor.Show(
            MonitorStatus.Running,
            new AndroidDevice("emulator-5562", AdbDeviceState.Offline),
            new AndroidDevice("A1", AdbDeviceState.Online) { Model = "Uno" });
        window.UpdateLayout();

        string[] closed = VisibleTexts(window);
        Assert.Contains(UiText.SilentEmulators(1), closed);
        Assert.DoesNotContain("emulator-5562", closed);
        Assert.Contains("Uno", closed);

        Named<Expander>(window, "SilentEmulators").IsExpanded = true;
        window.UpdateLayout();
        string[] open = VisibleTexts(window);
        Assert.Contains("emulator-5562", open);
        Assert.Contains(UiText.SilentEmulatorHelp(5563), open);

        _monitor.Show(MonitorStatus.Running, new AndroidDevice("emulator-5562", AdbDeviceState.Online));
        window.UpdateLayout();
        Assert.False(Named<Expander>(window, "SilentEmulators").IsEffectivelyVisible);
        Assert.Contains("emulator-5562", VisibleTexts(window));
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
        Rect area = new(picture.TranslatePoint(default, window)!.Value, picture.Bounds.Size);
        Assert.Equal(0.5, area.Width / area.Height, 0.02);
        AssertPattern(window, area);
        window.Close();
    }

    /// <summary>Todo el camino real, desde adb hasta los píxeles de la ventana. Solo el móvil es simulado.</summary>
    [AvaloniaFact]
    public async Task Draws_the_live_screen_and_follows_its_rotation()
    {
        await using var server = new FakeAdbServer();
        var phone = new FakePhone("A1") { Video = { FrameInterval = TimeSpan.FromMilliseconds(50) } }; // dibujar sin tarjeta gráfica es lento
        server.Plug(phone);
        var adb = new AdbClient(new AdbEndpoint("127.0.0.1", server.Port));
        var clipboard = new StubClipboard { Text = "hola" };
        using var speaker = new StubSpeaker();
        using var videos = new StubVideoFolder();
        MainWindow window = Open(new LiveScreen(new ScrcpyConnector(adb, NullLogger.Instance), () => speaker), new DeviceProbe(adb), clipboard, videos);
        _monitor.Show(MonitorStatus.Running, new AndroidDevice("A1", AdbDeviceState.Online));
        LiveViewModel live = ((MainWindowViewModel)window.DataContext!).Screen.Live;
        VideoView view = window.GetVisualDescendants().OfType<VideoView>().Single();

        live.ToggleCommand.Execute(null);
        await Eventually.TrueAsync(() => SizeOf(live) == new PixelSize(540, 1200));
        window.UpdateLayout();
        Assert.Null(live.Status);
        Assert.Equal(540.0 / 1200, view.PictureArea.Width / view.PictureArea.Height, 0.01);
        AssertPattern(window, view.PictureArea.Translate(view.TranslatePoint(default, window)!.Value));

        // Arrastrar de abajo a la derecha hacia arriba a la izquierda, y soltar ya fuera de la imagen.
        Point At(double x, double y) =>
            view.TranslatePoint(view.PictureArea.TopLeft + new Point(view.PictureArea.Width * x, view.PictureArea.Height * y), window)!.Value;
        await Eventually.TrueAsync(() => view.Phone is not null);
        window.MouseDown(At(0.75, 0.75), MouseButton.Left);
        window.MouseMove(At(0.5, 0.5));
        await Eventually.TrueAsync(() => phone.Video.Input.Orders.Count == 2);
        window.MouseMove(At(-0.5, 0.25));
        window.MouseUp(At(-0.5, 0.25), MouseButton.Left);
        window.MouseWheel(At(0.5, 0.5), new Vector(0, -1));
        await Eventually.TrueAsync(() => phone.Video.Input.Orders.Count == 5);
        AssertTouch(0, 405, 900, phone.Video.Input.Orders[0]);
        AssertTouch(2, 270, 600, phone.Video.Input.Orders[1]);
        AssertTouch(2, 0, 300, phone.Video.Input.Orders[2]);
        AssertTouch(1, 0, 300, phone.Video.Input.Orders[3]);
        Assert.Equal(-1, Assert.IsType<ScrollOrder>(phone.Video.Input.Orders[4]).Up);

        // El clic dejó el teclado en el móvil. Los botones no se lo quitan.
        window.KeyTextInput("ñu¿");
        window.KeyPressQwerty(PhysicalKey.Backspace, RawInputModifiers.None);
        Button recents = window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "RecentsButton");
        Point button = recents.TranslatePoint(recents.Bounds.WithX(0).WithY(0).Center, window)!.Value;
        window.MouseDown(button, MouseButton.Left);
        window.MouseUp(button, MouseButton.Left);
        window.KeyTextInput("é");
        window.MouseDown(At(0.5, 0.5), MouseButton.Right);
        await Eventually.TrueAsync(() => phone.Video.Input.Orders is [.., BackOrder { Action: 1 }]);
        Assert.Equal("ñué", phone.Video.Input.Field.Text);
        Assert.Contains(new KeyOrder(0, 187, 0), phone.Video.Input.Orders);

        // Ctrl+V trae lo del PC, y lo que se escribe justo después no se le adelanta. Ctrl+C lleva lo del móvil al PC.
        window.KeyPressQwerty(PhysicalKey.V, RawInputModifiers.Control);
        window.KeyTextInput("!");
        window.KeyPressQwerty(PhysicalKey.C, RawInputModifiers.Control);
        await Eventually.TrueAsync(() => clipboard.Text == "ñuéhola!");

        // Grabar el giro deja dos videos. El sonido llega mientras tanto.
        live.Recording.ToggleCommand.Execute(null);
        await Task.Delay(300, TestContext.Current.CancellationToken);
        phone.Video.Rotate();
        await Eventually.TrueAsync(() => SizeOf(live) == new PixelSize(1200, 540));
        AssertPattern(window, view.PictureArea.Translate(view.TranslatePoint(default, window)!.Value));

        live.Recording.ToggleCommand.Execute(null);
        await Eventually.TrueAsync(() => !live.Recording.IsRecording);
        Assert.Equal(2, Directory.GetFiles(videos.Path, "*.mp4").Length);
        Assert.True(speaker.Samples > 0);

        await Eventually.TrueAsync(() =>
        {
            window.CaptureRenderedFrame()?.Dispose(); // sin pantalla, la ventana solo se dibuja si alguien la mira
            return live.Stats.Latest is { Delay: not null, PhoneCpuPercent: not null };
        });
        window.UpdateLayout();
        Assert.Contains(live.Stats.Text, VisibleTexts(window));
        LiveReading reading = live.Stats.Latest!;
        Assert.Equal(1200, reading.Video.Width);
        Assert.InRange(reading.PhoneCpuPercent!.Value, 20, 30); // el móvil simulado dice 25
        Assert.True(reading.Delay!.Value.Middle + reading.Delay.Value.Error >= phone.Video.EncodeDelay);

        window.GetVisualDescendants().OfType<ComboBox>().Single(c => c.Name == "FrameRateBox").SelectedIndex = 1;
        await Eventually.TrueAsync(() => phone.Video.Options["max_fps"] == "30" && SizeOf(live) == new PixelSize(1200, 540));

        await live.StopAsync();
        Assert.Equal(0, phone.Video.Sessions);
        Assert.True(speaker.IsClosed);
        window.Close();
    }

    private static void AssertTouch(int action, int x, int y, PhoneOrder order)
    {
        TouchOrder touch = Assert.IsType<TouchOrder>(order);
        Assert.Equal(action, touch.Action);
        Assert.InRange(touch.X, x - 2, x + 2); // la ventana de prueba dibuja la imagen reducida
        Assert.InRange(touch.Y, y - 2, y + 2);
    }

    /// <summary>Comprueba el color de cada cuarto. El video los cambia un poco al comprimir.</summary>
    private static void AssertPattern(MainWindow window, Rect area)
    {
        using WriteableBitmap frame = window.CaptureRenderedFrame()!;
        AssertColor(TestPattern.TopLeft, PixelAt(frame, area, 0.1, 0.1));
        AssertColor(TestPattern.TopRight, PixelAt(frame, area, 0.9, 0.1));
        AssertColor(TestPattern.BottomLeft, PixelAt(frame, area, 0.1, 0.9));
        AssertColor(TestPattern.BottomRight, PixelAt(frame, area, 0.9, 0.9));
    }

    private static void AssertColor(int expected, int actual)
    {
        for (int shift = 0; shift <= 16; shift += 8)
        {
            Assert.InRange(((actual >> shift) & 0xFF) - ((expected >> shift) & 0xFF), -5, 5);
        }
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

    [AvaloniaFact]
    public async Task Connects_a_phone_over_wifi_and_shows_it()
    {
        _connector.Services = [new WirelessService("adb-A", WirelessServiceKind.Pairing, "192.0.2.1:37001")];
        MainWindow window = Open();
        _monitor.Show(MonitorStatus.Running);
        Named<Button>(window, "WirelessButton").Command!.Execute(null);
        window.UpdateLayout();
        TextBox code = Named<TextBox>(window, "CodeBox");
        await Eventually.TrueAsync(() => Named<TextBox>(window, "PairAddressBox").Text == "192.0.2.1:37001");
        Assert.False(Named<Button>(window, "PairButton").IsEffectivelyEnabled);

        code.Focus();
        window.KeyTextInput("123 456");
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        await Eventually.TrueAsync(() => _connector.Calls.Contains("pair 192.0.2.1:37001 123456"));
        _monitor.Show(MonitorStatus.Running, new AndroidDevice("adb-A._adb-tls-connect._tcp", AdbDeviceState.Online) { Model = "Uno" });
        window.UpdateLayout();

        string[] texts = VisibleTexts(window);
        Assert.DoesNotContain(UiText.WirelessTitle, texts);
        Assert.Contains(UiText.Wireless, texts);
        Assert.Equal("Uno", ((MainWindowViewModel)window.DataContext!).Screen.Device?.Name);

        window.GetVisualDescendants().OfType<Button>().Single(b => b.Content as string == UiText.Disconnect).Command!
            .Execute(((MainWindowViewModel)window.DataContext!).Devices.Items[0]);
        Assert.Contains("disconnect adb-A._adb-tls-connect._tcp", _connector.Calls);
        window.Close();
    }

    [AvaloniaFact]
    public async Task Sends_dropped_files_and_asks_before_installing()
    {
        string folder = Directory.CreateTempSubdirectory("remoices").FullName;
        string photo = Path.Combine(folder, "foto.jpg");
        string app = Path.Combine(folder, "juego.apk");
        await File.WriteAllTextAsync(photo, "foto", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(app, "apk", TestContext.Current.CancellationToken);
        MainWindow window = Open();
        _monitor.Show(MonitorStatus.Running, new AndroidDevice("A1", AdbDeviceState.Online) { Model = "Uno" });
        window.UpdateLayout();
        using var dragged = new DataTransfer();
        foreach (string path in (string[])[photo, app])
        {
            dragged.Add(DataTransferItem.CreateFile((await window.StorageProvider.TryGetFileFromPathAsync(new Uri(path)))!));
        }

        window.CaptureRenderedFrame()?.Dispose(); // sin haber dibujado, la ventana no sabe qué hay bajo el ratón
        window.DragDrop(new Point(600, 300), RawDragEventType.DragOver, dragged, DragDropEffects.Copy);
        Assert.True(Named<Border>(window, "DropHint").IsVisible);
        window.DragDrop(new Point(100, 300), RawDragEventType.Drop, dragged, DragDropEffects.Copy);
        await Eventually.TrueAsync(() => _transfers.Calls.Contains("send A1 foto.jpg foto"));
        window.UpdateLayout();

        Assert.False(Named<Border>(window, "DropHint").IsVisible);
        Assert.Contains(UiText.InstallQuestion(["juego.apk"], "Uno"), VisibleTexts(window));
        Assert.DoesNotContain(_transfers.Calls, c => c.StartsWith("install", StringComparison.Ordinal));

        Named<Button>(window, "InstallButton").Command!.Execute(null);
        await Eventually.TrueAsync(() => _transfers.Calls.Contains("install A1 apk"));
        window.Close();
        Directory.Delete(folder, recursive: true);
    }

    private static PixelSize SizeOf(LiveViewModel live) => (live.Surface as VideoSurface)?.Size ?? default;

    private static T Named<T>(MainWindow window, string name)
        where T : Control =>
        window.GetVisualDescendants().OfType<T>().Single(c => c.Name == name);

    private static T Named<T>(MainWindow window)
        where T : Control =>
        window.GetVisualDescendants().OfType<T>().Single();

    private MainWindow Open(ILiveScreen? live = null, IDeviceProbe? probe = null, StubClipboard? clipboard = null, IVideoFolder? videos = null)
    {
        var recording = new RecordingViewModel(new SessionRecorder(), videos ?? new StubVideoFolder(), TimeProvider.System);
        var setup = new AdbSetupViewModel(new StubInstaller(), null, _monitor.RetryNow);
        var window = new MainWindow
        {
            DataContext = new MainWindowViewModel(
                new DeviceListViewModel(_monitor, setup, _wireless, action => action(), TimeProvider.System),
                new ScreenViewModel(new AvaloniaToolkit(), StubLiveScreen.ViewModel(live ?? new StubLiveScreen(), probe: probe, clipboard: clipboard, recording: recording), _transfers.ViewModel, new StubScreenshots { Png = TestPattern.Png(540, 1080) }, new StubSaver(), TimeProvider.System),
                new PcListViewModel(_pcs, action => action()),
                PcSharing.Screen(_pcs)),
        };
        window.Show();
        return window;
    }
}
