using Avalonia.Headless.XUnit;
using RemoteDevices.Scrcpy;
using RemoteDevices.Viewer.Text;
using RemoteDevices.Viewer.ViewModels;

namespace RemoteDevices.Viewer.Tests;

public sealed class LiveViewModelTests
{
    private readonly StubLiveScreen _phone = new();
    private readonly LiveViewModel _live;

    public LiveViewModelTests() => _live = new LiveViewModel(_phone) { Serial = "A1" };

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
    public async Task Turns_off_when_another_phone_is_selected()
    {
        _live.ToggleCommand.Execute(null);

        _live.Serial = "B2";

        Assert.False(_live.IsOn);
        Assert.Null(_live.Status);
        await _live.StopAsync();
        Assert.Null(_live.Status);
    }
}
