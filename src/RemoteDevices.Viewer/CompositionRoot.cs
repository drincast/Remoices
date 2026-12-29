using Avalonia.Controls;
using Avalonia.Threading;
using Microsoft.Extensions.Logging;
using RemoteDevices.Adb;
using RemoteDevices.Adb.Setup;
using RemoteDevices.Adb.Wireless;
using RemoteDevices.Android.Devices;
using RemoteDevices.Android.Diagnostics;
using RemoteDevices.Android.Files;
using RemoteDevices.Android.Screen;
using RemoteDevices.Android.Wireless;
using RemoteDevices.Core;
using RemoteDevices.Core.Logging;
using RemoteDevices.Core.Platform;
using RemoteDevices.Link.Files;
using RemoteDevices.Link.Identity;
using RemoteDevices.Pc;
using RemoteDevices.Scrcpy;
using RemoteDevices.Video.Recorder;
using RemoteDevices.Video.Sound;
using RemoteDevices.Viewer.Services;
using RemoteDevices.Viewer.Text;
using RemoteDevices.Viewer.ViewModels;

namespace RemoteDevices.Viewer;

/// <summary>Único lugar donde se crean y conectan los servicios de la app.</summary>
public sealed class CompositionRoot : IAsyncDisposable
{
    private readonly FileLoggerProvider _logs;
    private readonly HttpClient _http = new();
    private readonly DeviceMonitor _monitor;

    public CompositionRoot(AppPaths paths, AdbEndpoint endpoint)
    {
        ArgumentNullException.ThrowIfNull(paths);
        _logs = new FileLoggerProvider(paths.Logs);
        ILogger log = _logs.CreateLogger("App");
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            log.LogCritical(e.ExceptionObject as Exception, "Error no controlado");
        TaskScheduler.UnobservedTaskException += (_, e) =>
            log.LogError(e.Exception, "Error en una tarea en segundo plano");
        log.LogInformation("{Name} {Version} en {System}", ProductInfo.Name, ProductInfo.Version, Environment.OSVersion);

        var adb = new AdbClient(endpoint);
        var starter = new AdbServerStarter(adb, new AdbLocator(paths.Tools), endpoint, _logs.CreateLogger("Adb"));
        _monitor = new DeviceMonitor(adb, starter, _logs.CreateLogger("Devices"));

        AdbDownload? download = AdbDownload.ForThisSystem();
        var setup = new AdbSetupViewModel(new AdbInstaller(_http, download, paths.Tools), download, _monitor.RetryNow);
        var wireless = new WirelessViewModel(new WirelessConnector(new AdbWireless(endpoint)));
        var preferences = new PreferencesViewModel(new SettingsFile<Preferences>(paths.Preferences, SettingsJson.Default.Preferences));
        var clipboard = new PcClipboard(() => Window);
        var pcs = new PcConnector(
            () => MachineIdentity.LoadOrCreate(paths.Identity), new PeerStore(paths.PairedPcs), PeerName.Mine, TimeProvider.System);
        MainWindow = new MainWindowViewModel(
            new DeviceListViewModel(_monitor, setup, wireless, action => Dispatcher.UIThread.Post(action)),
            new ScreenViewModel(
                new LiveViewModel(
                    new LiveScreen(new ScrcpyConnector(adb, _logs.CreateLogger("Scrcpy")), () => new Speaker()),
                    new QualityViewModel(new SettingsFile<VideoQuality>(paths.VideoQuality, SettingsJson.Default.VideoQuality)),
                    preferences,
                    clipboard,
                    new RecordingViewModel(new SessionRecorder(), new VideoFolder(() => Window), TimeProvider.System),
                    new LiveStatsViewModel(new DeviceProbe(adb), _logs.CreateLogger("Video"))),
                new TransferViewModel(new PhoneFiles(adb), new AppInstaller(adb), new FilePicker(() => Window, UiText.SendTitle)),
                new ScreenshotService(adb),
                new ImageSaver(() => Window),
                TimeProvider.System),
            new PcListViewModel(pcs, action => Dispatcher.UIThread.Post(action)),
            new PcScreenViewModel(
                pcs,
                new PcClipboardViewModel(clipboard, preferences),
                new PcTransferViewModel(new FilePicker(() => Window, UiText.PcSendTitle), ReceivedFolder.ForCurrentUser())));
    }

    public MainWindowViewModel MainWindow { get; }

    /// <summary>Ventana que muestra los diálogos del sistema.</summary>
    public TopLevel? Window { get; set; }

    public static CompositionRoot CreateDefault() => new(AppPaths.ForCurrentUser(), AdbEndpoint.Default);

    public void Start() => _monitor.Start();

    public async ValueTask DisposeAsync()
    {
        await MainWindow.Screen.Live.StopAsync().ConfigureAwait(false);
        await MainWindow.Screen.Transfers.StopAsync().ConfigureAwait(false);
        MainWindow.Devices.Wireless.Dispose();
        MainWindow.Pcs.Add.Dispose();
        MainWindow.PcScreen.Dispose();
        await MainWindow.PcScreen.Transfers.StopAsync().ConfigureAwait(false);
        await _monitor.DisposeAsync().ConfigureAwait(false);
        _http.Dispose();
        _logs.Dispose();
    }
}
