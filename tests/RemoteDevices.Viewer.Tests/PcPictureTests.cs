using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.VisualTree;
using Microsoft.Extensions.Logging.Abstractions;
using RemoteDevices.Agent.Core.Clipboard;
using RemoteDevices.Agent.Core.Screen;
using RemoteDevices.Agent.Tests;
using RemoteDevices.Link.Identity;
using RemoteDevices.Link.Messages.Screen;
using RemoteDevices.Viewer.Text;
using RemoteDevices.Viewer.Video;
using RemoteDevices.Viewer.ViewModels;
using RemoteDevices.Viewer.Views;

namespace RemoteDevices.Viewer.Tests;

/// <summary>De la pantalla del agente a la ventana del visor, por la red local y con el video de verdad.</summary>
public sealed class PcPictureTests : IDisposable
{
    private readonly StubScreens _screens = new();
    private readonly AgentFixture _agent;

    public PcPictureTests() => _agent = new AgentFixture(
        session => new ScreenFeature(session, _screens, NullLogger.Instance),
        session => new ClipboardFeature(session, new StubClipboardDevice(), NullLogger.Instance));

    public void Dispose() => _agent.Dispose();

    [AvaloniaFact]
    public async Task Shows_the_other_screen_and_its_cursor()
    {
        (Window window, PcScreenViewModel view) = await OpenAsync();
        await Eventually.TrueAsync(() => view.Picture.HasPicture);
        Assert.Null(view.Picture.Status);

        _screens.Paint(0xE02020);

        PcView picture = window.GetVisualDescendants().OfType<PcView>().Single();
        await Eventually.TrueAsync(() => ColorAt(window, picture, 0.8, 0.8) is { R: > 200, G: < 60, B: < 60 });

        // El puntero inventado es un punto en 10, 20 de una pantalla de 320 por 200.
        Assert.NotEqual(ColorAt(window, picture, 0.8, 0.8), ColorAt(window, picture, 10.5 / 320, 20.5 / 200));
        view.ToggleCommand.Execute(null);
        window.Close();
    }

    [AvaloniaFact]
    public async Task Chooses_the_main_screen_and_changes_to_another()
    {
        (Window window, PcScreenViewModel view) = await OpenAsync();
        await Eventually.TrueAsync(() => view.Picture.HasPicture);
        Assert.Equal(["Pantalla 1 (320×200)", "Pantalla 2 (640×400)"], view.Picture.Screens.Select(screen => screen.Text));
        Assert.Equal("one", view.Picture.Selected?.Id);

        view.Picture.Selected = view.Picture.Screens[1];
        await Eventually.TrueAsync(() => view.Picture.Surface?.Size.Width == 640);
        view.Picture.IsLight = true;
        await Eventually.TrueAsync(() => view.Picture.Surface?.Size.Width == 320);

        Assert.Equal(["one", "two", "two"], _screens.Opened);
        view.ToggleCommand.Execute(null);
        window.Close();
    }

    [AvaloniaFact]
    public async Task Hides_the_old_picture_while_the_other_screen_is_protected()
    {
        (Window window, PcScreenViewModel view) = await OpenAsync();
        await Eventually.TrueAsync(() => view.Picture.HasPicture);

        _screens.Refusal = new ScreenUnavailableException(ScreenState.Protected, "Bloqueo.");
        _screens.Break(ScreenState.Protected);
        await Eventually.TrueAsync(() => view.Picture.Status == UiText.PcScreenState(ScreenState.Protected));
        Assert.False(view.Picture.HasPicture);

        _screens.Refusal = null;
        await Eventually.TrueAsync(() => view.Picture.HasPicture);
        Assert.Null(view.Picture.Status);
        view.ToggleCommand.Execute(null);
        window.Close();
    }

    [AvaloniaFact]
    public async Task Leaves_nothing_on_screen_after_the_other_pc_cuts()
    {
        (Window window, PcScreenViewModel view) = await OpenAsync();
        await Eventually.TrueAsync(() => view.Picture.Stats is not null);
        Assert.Contains("320×200", view.Picture.Stats, StringComparison.Ordinal);

        _agent.Host.Cut();

        await Eventually.TrueAsync(() => !view.IsOn);
        Assert.Equal((null, null, false), (view.Picture.Surface, view.Picture.Stats, view.Picture.HasPicture));
        Assert.Empty(view.Picture.Screens);
        window.Close();
    }

    private static Color ColorAt(Window window, PcView view, double x, double y)
    {
        using WriteableBitmap frame = window.CaptureRenderedFrame()!;
        Rect area = view.PictureArea;
        Point at = view.TranslatePoint(new Point(area.X + (area.Width * x), area.Y + (area.Height * y)), window)!.Value;
        using ILockedFramebuffer pixels = frame.Lock();
        int pixel = Marshal.ReadInt32(pixels.Address + ((int)at.Y * pixels.RowBytes) + ((int)at.X * 4));
        Color color = Color.FromUInt32((uint)pixel);
        return pixels.Format == PixelFormat.Rgba8888 ? new Color(255, color.B, color.G, color.R) : color;
    }

    private async Task<(Window Window, PcScreenViewModel View)> OpenAsync()
    {
        TrustedPeer peer = await _agent.PairAsync();
        var view = PcSharing.Screen(_agent.Viewer, new PcViewModel(peer));
        var window = new Window { Width = 800, Height = 700, Content = new PcScreenView { DataContext = view } };
        window.Show();
        view.ToggleCommand.Execute(null);
        return (window, view);
    }
}
