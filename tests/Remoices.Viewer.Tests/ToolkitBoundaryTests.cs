using System.Reflection;
using Remoices.Adb;
using Remoices.Android.Devices;
using Remoices.Video;
using Remoices.Viewer.Text;
using Remoices.Viewer.Toolkit;
using Remoices.Viewer.ViewModels;

namespace Remoices.Viewer.Tests;

/// <summary>Las pantallas no dependen de Avalonia, para poder cambiarla por otra librería sin tocarlas.</summary>
public sealed class ToolkitBoundaryTests
{
    private static readonly Assembly Core = typeof(MainWindowViewModel).Assembly;

    [Fact]
    public void The_view_models_and_what_they_use_do_not_know_avalonia()
    {
        var seen = new HashSet<string>();
        var guilty = new List<string>();
        Look(Core);

        Assert.True(guilty.Count == 0, "Usa Avalonia y no debería: " + string.Join(", ", guilty)
            + ". Lo que dependa de la ventana va en Remoices.Viewer, detrás de IUiToolkit o de una interfaz de Services.");
        Assert.Contains("Remoices.Video", seen); // de verdad se miraron los demás

        void Look(Assembly assembly)
        {
            foreach (AssemblyName used in assembly.GetReferencedAssemblies())
            {
                if (used.Name!.StartsWith("Avalonia", StringComparison.Ordinal))
                {
                    guilty.Add($"{assembly.GetName().Name} ({used.Name})");
                }
                else if (used.Name.StartsWith("Remoices", StringComparison.Ordinal) && seen.Add(used.Name))
                {
                    Look(Assembly.Load(used));
                }
            }
        }
    }

    [Fact]
    public void The_window_project_has_no_view_models()
    {
        IEnumerable<string> misplaced = typeof(App).Assembly.GetTypes()
            .Where(type => type.Name.EndsWith("ViewModel", StringComparison.Ordinal))
            .Select(type => type.Name);

        Assert.True(!misplaced.Any(), "Van en Remoices.Viewer.Core: " + string.Join(", ", misplaced));
    }

    /// <summary>Con una librería inventada: si la pantalla funciona, no hace falta Avalonia.</summary>
    [Fact]
    public async Task A_screen_works_with_another_toolkit()
    {
        var toolkit = new OtherToolkit();
        var screenshots = new StubScreenshots();
        LiveViewModel live = StubLiveScreen.ViewModel(new StubLiveScreen(), toolkit: toolkit);
        var screen = new ScreenViewModel(toolkit, live, new StubTransfers().ViewModel, screenshots, new StubSaver(), TimeProvider.System)
        {
            Device = new DeviceViewModel(new AndroidDevice("A1", AdbDeviceState.Online)),
        };

        await screen.CaptureCommand.ExecuteAsync(null);
        MemoryStream image = Assert.IsType<MemoryStream>(screen.Image);
        Assert.Equal(screenshots.Png, image.ToArray());

        live.ToggleCommand.Execute(null);
        OtherSurface surface = Assert.IsType<OtherSurface>(live.Surface);
        Assert.Equal(UiText.LiveStarting, live.Status);
        surface.Announce();
        Assert.Null(live.Status);

        await live.StopAsync();
        screen.Device = null;
        Assert.Null(live.Surface);
        Assert.False(image.CanRead); // la captura anterior se liberó
    }

    private sealed class OtherToolkit : IUiToolkit
    {
        public void Post(Action action) => action();

        public IVideoSurface CreateSurface(PlaybackMeter meter) => new OtherSurface();

        public IRemoteCursor CreateCursor() => throw new NotSupportedException();

        public IDisposable OpenImage(byte[] png) => new MemoryStream(png);
    }

    private sealed class OtherSurface : IVideoSurface
    {
        public event EventHandler? Updated;

        public bool HasPicture { get; private set; }

        public void Announce()
        {
            HasPicture = true;
            Updated?.Invoke(this, EventArgs.Empty);
        }

        public void Show(in YuvPicture picture)
        {
        }

        public void Dispose()
        {
        }
    }
}
