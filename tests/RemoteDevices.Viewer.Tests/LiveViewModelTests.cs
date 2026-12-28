using Avalonia.Headless.XUnit;
using RemoteDevices.Scrcpy;
using RemoteDevices.Viewer.Services;
using RemoteDevices.Viewer.Text;
using RemoteDevices.Viewer.ViewModels;

namespace RemoteDevices.Viewer.Tests;

public sealed class LiveViewModelTests
{
    private readonly StubLiveScreen _phone = new();
    private readonly StubStore<VideoQuality> _quality = new(new VideoQuality());
    private readonly StubClipboard _clipboard = new();
    private readonly LiveViewModel _live;

    public LiveViewModelTests()
    {
        _live = StubLiveScreen.ViewModel(_phone, _quality, clipboard: _clipboard);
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
    public async Task Shares_the_clipboard_in_both_directions()
    {
        StubPhone phone = await StartAsync();

        _phone.Targets[0].Copied("del móvil");
        await Eventually.TrueAsync(() => _clipboard.Text == "del móvil");
        _phone.Targets[0].Copied("del móvil"); // repetido: no se vuelve a escribir
        _clipboard.Text = "línea 1\r\nlínea 2";
        _live.PasteCommand.Execute(null);
        _clipboard.Text = null; // en el PC hay una imagen
        _live.PasteCommand.Execute(null);

        Assert.Equal(["línea 1\nlínea 2", null], phone.Pasted);
        Assert.Equal(1, _clipboard.Writes);
        await _live.StopAsync();
    }

    [AvaloniaFact]
    public async Task Does_not_share_the_clipboard_when_it_is_off()
    {
        await StartAsync();
        _live.Preferences.ShareClipboard = false;
        await Eventually.TrueAsync(() => _phone.Targets.Count == 2);
        var phone = new StubPhone();
        _phone.Targets[1].Started(phone);
        await Eventually.TrueAsync(() => _live.Phone == phone);

        _clipboard.Text = "contraseña";
        _phone.Targets[0].Copied("tarde"); // del video anterior, que sí la compartía
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        _live.PasteCommand.Execute(null);

        Assert.False(_phone.Options[1].ShareClipboard);
        Assert.Equal([null], phone.Pasted); // el móvil pega lo suyo
        Assert.Equal("contraseña", _clipboard.Text);
        await _live.StopAsync();
    }

    [AvaloniaFact]
    public async Task Goes_on_without_sound_and_says_why()
    {
        await StartAsync();

        _phone.Targets[0].SoundFailed("motivo");
        await Eventually.TrueAsync(() => _live.Notice is not null);

        Assert.Equal(UiText.SoundFailed("motivo"), _live.Notice);
        Assert.True(_live.IsOn);

        _live.Preferences.Sound = false;
        await Eventually.TrueAsync(() => _phone.Targets.Count == 2);
        Assert.Null(_live.Notice);
        Assert.False(_phone.Options[1].Sound);
        await _live.StopAsync();
    }

    [AvaloniaFact]
    public async Task Explains_when_the_text_does_not_fit()
    {
        StubPhone phone = await StartAsync();
        _clipboard.Text = new string('ñ', 140_000);

        _live.PasteCommand.Execute(null);

        Assert.Equal([""], phone.Pasted);
        Assert.Equal(UiText.ClipboardTooLong, _live.Notice);
        await _live.StopAsync();
        Assert.Null(_live.Notice);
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
        _quality.Save(new VideoQuality(1280, 30, 4));
        LiveViewModel live = StubLiveScreen.ViewModel(_phone, _quality);
        live.Serial = "A1";
        live.ToggleCommand.Execute(null);
        await Eventually.TrueAsync(() => _phone.Options.Count == 1);

        live.Quality.FrameRate = live.Quality.FrameRates.Single(c => c.Value == 15);
        await Eventually.TrueAsync(() => _phone.Options.Count == 2);

        Assert.Equal(new ScrcpyOptions { MaxSize = 1280, MaxFps = 30, BitRate = 4_000_000, ShareClipboard = true, Sound = true }, _phone.Options[0]);
        Assert.Equal(new ScrcpyOptions { MaxSize = 1280, MaxFps = 15, BitRate = 4_000_000, ShareClipboard = true, Sound = true }, _phone.Options[1]);
        Assert.Equal(new VideoQuality(1280, 15, 4), _quality.Settings);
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

    private async Task<StubPhone> StartAsync()
    {
        var phone = new StubPhone();
        _live.ToggleCommand.Execute(null);
        await Eventually.TrueAsync(() => _phone.Targets.Count == 1);
        _phone.Targets[0].Started(phone);
        await Eventually.TrueAsync(() => _live.Phone == phone);
        return phone;
    }
}
