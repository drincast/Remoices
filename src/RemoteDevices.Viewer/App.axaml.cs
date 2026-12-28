using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using RemoteDevices.Viewer.Views;

namespace RemoteDevices.Viewer;

public sealed partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var composition = CompositionRoot.CreateDefault();
            desktop.MainWindow = new MainWindow { DataContext = composition.MainWindow };
            composition.Window = desktop.MainWindow;
            desktop.Exit += (_, _) => composition.DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(3));
            composition.Start();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
