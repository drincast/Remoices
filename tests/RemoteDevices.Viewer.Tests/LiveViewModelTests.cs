using Avalonia.Headless.XUnit;
using RemoteDevices.Scrcpy;
using RemoteDevices.Viewer.Services;
using RemoteDevices.Viewer.Text;
using RemoteDevices.Viewer.ViewModels;

namespace RemoteDevices.Viewer.Tests;

public sealed class LiveViewModelTests
{
    private readonly StubLiveScreen _phone = new();
    private readonly StubQuality _quality = new();
    private readonly LiveViewModel _live;

    public LiveViewModelTests()
    {
        _live = StubLiveScreen.ViewModel(_phone, _quality);
        _live.Serial = "A1";
    }

    [AvaloniaFact]
    public async Task Turns_on_and_off_with_the_same_button()
    {
        Assert.Equal(UiText.LiveStart, _live.ToggleText);

        _live.ToggleCommand.Execute(null);
        Assert.Equal(UiText.LiveStop, _live.ToggleText);
        Assert.Equal(UiText.LiveStarting, _live.Status);

        _live.ToggleCommand.Execute(null);
        Assert.Equal(UiText.LiveStart, _live.ToggleText);
        Assert.Null(_live.Status);
        await _live.StopAsync();
    }

    [AvaloniaFact]
    public async Task Waits_for_the_previous_video_before_starting_another()
    {
        _phone.Cleanup = TimeSpan.FromMilliseconds(100);
        _live.ToggleCommand.Execute(null);
        await Eventually.TrueAsync(() => _phone.Started.Count == 1);

        _live.ToggleCommand.Execute(null);
        _live.ToggleCommand.Execute(null);
        await Eventually.TrueAsync(() => _phone.Started.Count == 2);

        Assert.False(_phone.Overlapped);
        Assert.True(_live.IsOn);
        await _live.StopAsync();
    }

    [AvaloniaFact]
    public async Task Explains_why_it_could_not_start()
    {
        _phone.Script = () => throw new ScrcpyException("motivo");

        _live.ToggleCommand.Execute(null);
        await Eventually.TrueAsync(() => !_live.IsOn);

        Assert.Equal(UiText.LiveFailed("motivo"), _live.Status);
    }

    [AvaloniaFact]
    public async Task Says_when_the_phone_stops_sending()
    {
        _phone.Script = () => Task.FromResult<string?>("motivo");

        _live.ToggleCommand.Execute(null);
        await Eventually.TrueAsync(() => !_live.IsOn);

        Assert.Equal(UiText.LiveEnded("motivo"), _live.Status);
    }

    [AvaloniaFact]
    public async Task Gives_control_of_the_phone_only_while_the_video_is_on()
    {
        var phone = new StubPhone();
        _live.ToggleCommand.Execute(null);
        await Eventually.TrueAsync(() => _phone.Targets.Count == 1);
        _phone.Targets[0].Started(phone);
        _phone.Targets[0].InputBlocked();
        await Eventually.TrueAsync(() => _live.Phone == phone && _live.IsInputBlocked);

        await _live.StopAsync();

        Assert.Null(_live.Phone);
        Assert.False(_live.IsInputBlocked);
        _phone.Targets[0].Started(phone); // un aviso tardío no revive el control
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.Null(_live.Phone);
    }

    [AvaloniaFact]
    public async Task Turns_off_when_another_phone_is_selected()
    {
        _live.ToggleCommand.Execute(null);

        _live.Serial = "B2";

        Assert.False(_live.IsOn);
        Assert.Null(_live.Status);
        await _live.StopAsync();
        Assert.Null(_live.Status);
    }

    [AvaloniaFact]
    public async Task Starts_with_the_saved_quality_and_restarts_when_it_changes()
    {
        _quality.Quality = new VideoQuality(1280, 30, 4);
        LiveViewModel live = StubLiveScreen.ViewModel(_phone, _quality);
        live.Serial = "A1";
        live.ToggleCommand.Execute(null);
        await Eventually.TrueAsync(() => _phone.Options.Count == 1);

        live.Quality.FrameRate = live.Quality.FrameRates.Single(c => c.Value == 15);
        await Eventually.TrueAsync(() => _phone.Options.Count == 2);

        Assert.Equal(new ScrcpyOptions { MaxSize = 1280, MaxFps = 30, BitRate = 4_000_000 }, _phone.Options[0]);
        Assert.Equal(new ScrcpyOptions { MaxSize = 1280, MaxFps = 15, BitRate = 4_000_000 }, _phone.Options[1]);
        Assert.Equal(new VideoQuality(1280, 15, 4), _quality.Quality);
        Assert.False(_phone.Overlapped);
        Assert.True(live.IsOn);
        await live.StopAsync();
    }

    [AvaloniaFact]
    public void Does_not_start_the_video_by_changing_the_quality()
    {
        _live.Quality.Size = _live.Quality.Sizes[0];

        Assert.False(_live.IsOn);
        Assert.Empty(_phone.Started);
    }
}
