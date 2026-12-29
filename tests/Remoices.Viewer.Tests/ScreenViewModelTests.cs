using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Remoices.Adb;
using Remoices.Android.Devices;
using Remoices.Viewer.Text;
using Remoices.Viewer.ViewModels;

namespace Remoices.Viewer.Tests;

public sealed class ScreenViewModelTests
{
    private static readonly AndroidDevice Phone = new("A1", AdbDeviceState.Online) { Manufacturer = "Acme", Model = "Uno/5G" };

    private readonly StubScreenshots _screenshots = new();
    private readonly StubSaver _saver = new();
    private readonly StubLiveScreen _live = new();
    private readonly ScreenViewModel _screen;

    public ScreenViewModelTests() =>
        _screen = new ScreenViewModel(new AvaloniaToolkit(), StubLiveScreen.ViewModel(_live), new StubTransfers().ViewModel, _screenshots, _saver, TimeProvider.System)
        {
            Device = new DeviceViewModel(Phone),
        };

    [AvaloniaFact]
    public async Task Captures_and_saves_the_original_file()
    {
        Assert.False(_screen.SaveCommand.CanExecute(null));

        await _screen.CaptureCommand.ExecuteAsync(null);
        await _screen.SaveCommand.ExecuteAsync(null);

        Assert.Equal(new Avalonia.PixelSize(40, 80), Assert.IsType<Bitmap>(_screen.Image).PixelSize);
        Assert.Equal(_screenshots.Png, _saver.Saved);
        Assert.Matches(@"^Remoices_Acme-Uno-5G_\d{8}-\d{6}\.png$", _saver.Name);
        Assert.Equal(UiText.Saved("imagen.png"), _screen.Status);
    }

    [AvaloniaFact]
    public async Task Says_nothing_when_saving_is_cancelled()
    {
        _saver.Path = null;
        await _screen.CaptureCommand.ExecuteAsync(null);

        await _screen.SaveCommand.ExecuteAsync(null);

        Assert.Null(_screen.Status);
    }

    [AvaloniaFact]
    public async Task Keeps_the_last_image_when_a_capture_fails()
    {
        await _screen.CaptureCommand.ExecuteAsync(null);
        _screenshots.Error = new AdbException("motivo");

        await _screen.CaptureCommand.ExecuteAsync(null);

        Assert.NotNull(_screen.Image);
        Assert.Contains("motivo", _screen.Status, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task Explains_a_damaged_image()
    {
        _screenshots.Png = [1, 2, 3];

        await _screen.CaptureCommand.ExecuteAsync(null);

        Assert.Equal(UiText.InvalidImage, _screen.Status);
    }

    [AvaloniaFact]
    public async Task Ignores_an_image_of_a_phone_that_is_no_longer_selected()
    {
        _screenshots.Gate = new TaskCompletionSource();
        Task capture = _screen.CaptureCommand.ExecuteAsync(null);

        _screen.Device = new DeviceViewModel(Phone with { Serial = "B2" });
        _screenshots.Gate.SetResult();
        await capture;

        Assert.Null(_screen.Image);
        Assert.Null(_screen.Status);
    }

    [AvaloniaFact]
    public void Follows_the_permission_of_the_phone()
    {
        Assert.True(_screen.CaptureCommand.CanExecute(null));

        _screen.Device!.Device = Phone with { State = AdbDeviceState.Unauthorized };

        Assert.False(_screen.CaptureCommand.CanExecute(null));
    }

    [AvaloniaFact]
    public async Task Hides_the_last_capture_while_the_video_is_on()
    {
        await _screen.CaptureCommand.ExecuteAsync(null);
        Assert.True(_screen.ShowImage);

        _screen.Live.ToggleCommand.Execute(null);
        Assert.False(_screen.ShowImage);
        await _screen.CaptureCommand.ExecuteAsync(null);

        Assert.Equal(UiText.CapturedWhileLive, _screen.Status);
        await _screen.Live.StopAsync();
        Assert.True(_screen.ShowImage);
    }

    [AvaloniaFact]
    public void Turns_the_video_off_when_the_phone_is_gone()
    {
        _screen.Live.ToggleCommand.Execute(null);
        Assert.True(_screen.Live.IsOn);

        _screen.Device = null;

        Assert.False(_screen.Live.IsOn);
        Assert.False(_screen.Live.ToggleCommand.CanExecute(null));
    }
}
