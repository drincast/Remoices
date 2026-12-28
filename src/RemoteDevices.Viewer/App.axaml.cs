using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using RemoteDevices.Viewer.Views;

namespace RemoteDevices.Viewer;

public sealed partial class App : Application
{
    // Para cerrar bien también cuando lo pide el sistema: hay una grabación que guardar y un móvil que limpiar.
    private readonly List<PosixSignalRegistration> _signals = [];

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var composition = CompositionRoot.CreateDefault();
            desktop.MainWindow = new MainWindow { DataContext = composition.MainWindow };
            composition.Window = desktop.MainWindow;
            desktop.Exit += (_, _) => composition.DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(3));
            _signals.Add(PosixSignalRegistration.Create(PosixSignal.SIGTERM, Close));
            _signals.Add(PosixSignalRegistration.Create(PosixSignal.SIGINT, Close));
            composition.Start();

            void Close(PosixSignalContext signal)
            {
                signal.Cancel = true;
                Dispatcher.UIThread.Post(() => desktop.Shutdown());
            }
        }

        base.OnFrameworkInitializationCompleted();
    }
}
