using Avalonia;
using Avalonia.Headless;
using Remoices.Viewer.Tests;

[assembly: AvaloniaTestApplication(typeof(TestApp))]

namespace Remoices.Viewer.Tests;

/// <summary>Arranca la app real sin pantalla, dibujando con Skia para poder revisar píxeles.</summary>
public static class TestApp
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UseSkia()
            .WithInterFont()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
