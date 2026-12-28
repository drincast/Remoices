using Microsoft.Extensions.Logging;
using RemoteDevices.Core;
using RemoteDevices.Core.Logging;
using RemoteDevices.Core.Platform;
using RemoteDevices.Viewer.ViewModels;

namespace RemoteDevices.Viewer;

/// <summary>Único lugar donde se crean y conectan los servicios de la app.</summary>
public sealed class CompositionRoot : IDisposable
{
    private readonly FileLoggerProvider _logs;

    public CompositionRoot(AppPaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        _logs = new FileLoggerProvider(paths.Logs);
        ILogger log = _logs.CreateLogger("App");
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            log.LogCritical(e.ExceptionObject as Exception, "Error no controlado");
        TaskScheduler.UnobservedTaskException += (_, e) =>
            log.LogError(e.Exception, "Error en una tarea en segundo plano");
        log.LogInformation("{Name} {Version} en {System}", ProductInfo.Name, ProductInfo.Version, Environment.OSVersion);

        MainWindow = new MainWindowViewModel();
    }

    public MainWindowViewModel MainWindow { get; }

    public static CompositionRoot CreateDefault() => new(AppPaths.ForCurrentUser());

    public void Dispose() => _logs.Dispose();
}
