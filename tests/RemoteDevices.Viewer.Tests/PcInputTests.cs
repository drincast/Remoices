using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Microsoft.Extensions.Logging.Abstractions;
using RemoteDevices.Agent.Core.Clipboard;
using RemoteDevices.Agent.Core.Input;
using RemoteDevices.Agent.Core.Screen;
using RemoteDevices.Agent.Tests;
using RemoteDevices.Link.Messages.Input;
using RemoteDevices.Viewer.Text;
using RemoteDevices.Viewer.Video;
using RemoteDevices.Viewer.ViewModels;
using RemoteDevices.Viewer.Views;
using PointerButton = RemoteDevices.Link.Messages.Input.PointerButton;

namespace RemoteDevices.Viewer.Tests;

/// <summary>Del ratón y el teclado de la ventana del visor a los del agente.</summary>
public sealed class PcInputTests : IDisposable
{
    private readonly StubInput _device = new();
    private readonly AgentFixture _agent;

    public PcInputTests() => _agent = new AgentFixture(
        session => new ScreenFeature(session, new StubScreens(), NullLogger.Instance),
        session => new InputFeature(session, _device, NullLogger.Instance),
        session => new ClipboardFeature(session, new StubClipboardDevice(), NullLogger.Instance));

    public void Dispose() => _agent.Dispose();

    [Theory]
    [InlineData(Key.Enter, KeyModifiers.None, null, RemoteKey.Enter, '\0')]
    [InlineData(Key.F5, KeyModifiers.None, null, RemoteKey.F5, '\0')]
    [InlineData(Key.C, KeyModifiers.Control, "\u0003", RemoteKey.Character, 'c')]
    [InlineData(Key.C, KeyModifiers.Control | KeyModifiers.Shift, "C", RemoteKey.Character, 'c')]
    [InlineData(Key.D1, KeyModifiers.Control | KeyModifiers.Shift, "!", RemoteKey.Character, '1')]
    [InlineData(Key.C, KeyModifiers.Control | KeyModifiers.Alt, "c", RemoteKey.Character, 'c')]
    [InlineData(Key.Oem3, KeyModifiers.Control, null, RemoteKey.Character, 'ñ')]
    public void Sends_orders_as_keys(Key key, KeyModifiers held, string? symbol, RemoteKey expected, char character) =>
        Assert.Equal((expected, character), PcKeyboardInput.ToRemote(key, held, symbol, learned: 'ñ'));

    [Theory]
    [InlineData(Key.A, KeyModifiers.None, "a")]
    [InlineData(Key.A, KeyModifiers.Shift, "A")]
    [InlineData(Key.Q, KeyModifiers.Control | KeyModifiers.Alt, "@")] // AltGr en Windows
    [InlineData(Key.Tab, KeyModifiers.Meta, null)] // la tecla de Windows es de este PC
    [InlineData(Key.LWin, KeyModifiers.None, null)]
    public void Leaves_text_and_the_windows_key_alone(Key key, KeyModifiers held, string? symbol) =>
        Assert.Null(PcKeyboardInput.ToRemote(key, held, symbol, learned: null));

    [Fact]
    public void Locates_the_pointer_in_the_picture()
    {
        var area = new Rect(100, 50, 200, 100);

        Assert.Equal(new Point(0.5, 0.5), PcPointerInput.ToPicture(new Point(200, 100), area, clamp: false));
        Assert.Null(PcPointerInput.ToPicture(new Point(99, 100), area, clamp: false));
        Assert.Equal(new Point(0, 1), PcPointerInput.ToPicture(new Point(99, 400), area, clamp: true));
        Assert.Null(PcPointerInput.ToPicture(new Point(0, 0), default, clamp: true));
        Assert.Equal(PointerButton.Back, PcPointerInput.ToRemote(MouseButton.XButton1));
    }

    [AvaloniaFact]
    public async Task What_is_done_on_the_picture_happens_in_the_other_pc()
    {
        (Window window, PcScreenViewModel view, Point center) = await OpenAsync();

        window.MouseDown(center, MouseButton.Left);
        window.MouseUp(center, MouseButton.Left);
        window.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
        window.KeyRelease(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
        window.KeyTextInput("ñ€");
        window.KeyPress(Key.V, RawInputModifiers.Control, PhysicalKey.V, "v");
        window.KeyRelease(Key.V, RawInputModifiers.Control, PhysicalKey.V, "v");
        window.MouseWheel(center, new Vector(0, -1));

        await DoneAsync("one:(50,50) +Left one:(50,50) -Left +Down -Down «ñ€» +ControlLeft +v -v -ControlLeft one:(50,50) wheel(0,-120)");
        await CloseAsync(window, view);
    }

    [AvaloniaFact]
    public async Task Watching_only_sends_nothing_and_lets_go_of_what_was_pressed()
    {
        (Window window, PcScreenViewModel view, Point center) = await OpenAsync();
        window.MouseDown(center, MouseButton.Left);
        await DoneAsync("one:(50,50) +Left");

        view.Picture.IsControlling = false;
        window.MouseUp(center, MouseButton.Left);
        window.KeyTextInput("nada");
        await DoneAsync("one:(50,50) +Left -Left");

        view.Picture.IsControlling = true;
        view.Picture.SendKeysCommand.Execute(PcShortcut.ForComputer[^1]);
        await DoneAsync("one:(50,50) +Left -Left +AltLeft +F4 -F4 -AltLeft");
        await CloseAsync(window, view);
    }

    [AvaloniaFact]
    public async Task Lets_go_of_the_keys_when_the_window_loses_the_keyboard()
    {
        (Window window, PcScreenViewModel view, Point center) = await OpenAsync();
        window.MouseDown(center, MouseButton.Left);
        window.MouseUp(center, MouseButton.Left);
        await DoneAsync("one:(50,50) +Left one:(50,50) -Left");
        _device.Clear();

        window.KeyPress(Key.LeftAlt, RawInputModifiers.None, PhysicalKey.AltLeft, null);
        await DoneAsync("+AltLeft");
        Button other = window.GetVisualDescendants().OfType<Button>().First(button => button.IsEffectivelyVisible && button.IsEffectivelyEnabled);
        other.Focus();

        await DoneAsync("+AltLeft -AltLeft");
        await CloseAsync(window, view);
    }

    [AvaloniaFact]
    public async Task Leaves_full_screen_when_the_other_pc_cuts()
    {
        (Window window, PcScreenViewModel view, _) = await OpenAsync();
        view.IsFullScreen = true;

        _agent.Host.Cut();

        // Si se quedara así, no habría forma de volver a ver los botones.
        await Eventually.TrueAsync(() => !view.IsOn && !view.IsFullScreen);
        window.Close();
    }

    [AvaloniaFact]
    public async Task Explains_a_window_that_cannot_be_touched()
    {
        _device.State = InputState.Elevated;

        (Window window, PcScreenViewModel view, _) = await OpenAsync();

        await Eventually.TrueAsync(() => view.Picture.InputProblem == UiText.PcInputState(InputState.Elevated));
        Assert.NotNull(view.Picture.InputProblem);
        await CloseAsync(window, view);
    }

    private static async Task CloseAsync(Window window, PcScreenViewModel view)
    {
        view.ToggleCommand.Execute(null);
        await Eventually.TrueAsync(() => !view.IsOn && view.Picture.Input is null);
        window.Close();
    }

    private async Task<(Window Window, PcScreenViewModel View, Point Center)> OpenAsync()
    {
        var view = PcSharing.Screen(_agent.Viewer, new PcViewModel(await _agent.PairAsync()));
        var window = new Window { Width = 800, Height = 700, Content = new PcScreenView { DataContext = view } };
        window.Show();
        view.ToggleCommand.Execute(null);
        PcView picture = window.GetVisualDescendants().OfType<PcView>().Single();
        await Eventually.TrueAsync(() => view.Picture.HasPicture && picture.PictureArea.Width > 0 && picture.IsEffectivelyVisible);
        return (window, view, picture.TranslatePoint(picture.PictureArea.Center, window)!.Value);
    }

    private async Task DoneAsync(string expected)
    {
        for (int turn = 0; turn < 200 && _device.Done != expected; turn++)
        {
            await Task.Delay(25, TestContext.Current.CancellationToken);
        }

        Assert.Equal(expected, _device.Done);
    }
}
