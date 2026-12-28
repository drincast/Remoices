using Avalonia.Headless.XUnit;
using RemoteDevices.Core.Media;
using RemoteDevices.Simulation;
using RemoteDevices.Video.Recorder;
using RemoteDevices.Viewer.Services;
using RemoteDevices.Viewer.Text;
using RemoteDevices.Viewer.ViewModels;

namespace RemoteDevices.Viewer.Tests;

public sealed class RecordingViewModelTests : IDisposable
{
    private readonly StubLiveScreen _screen = new();
    private readonly StubVideoFolder _folder = new();
    private readonly StubPhone _phone = new();
    private readonly RecordingViewModel _recording;
    private readonly LiveViewModel _live;

    public RecordingViewModelTests()
    {
        _recording = new RecordingViewModel(new SessionRecorder(), _folder, TimeProvider.System) { DeviceName = "Mi móvil/13" };
        _live = StubLiveScreen.ViewModel(_screen, recording: _recording);
        _live.Serial = "A1";
    }

    public void Dispose() => _folder.Dispose();

    [AvaloniaFact]
    public async Task Records_only_while_there_is_video()
    {
        Assert.False(_recording.ToggleCommand.CanExecute(null));
        await StartAsync();
        Assert.True(_recording.ToggleCommand.CanExecute(null));

        _recording.ToggleCommand.Execute(null);
        Assert.Equal(UiText.RecordStop, _recording.ToggleText);
        Assert.Equal(UiText.Recording(TimeSpan.Zero), _recording.Status);
        Assert.Equal(1, _phone.Refreshes); // para no esperar por un fotograma completo
        Send();
        _recording.ToggleCommand.Execute(null);
        await Eventually.TrueAsync(() => !_recording.IsRecording);

        string file = Assert.Single(Directory.GetFiles(_folder.Path));
        Assert.Matches(@"^RemoteDevices_Mi-móvil-13_\d{8}-\d{6}\.mp4$", Path.GetFileName(file));
        Assert.Equal(UiText.Recorded([file], null), _recording.Status);
        Assert.True(_recording.HasSaved);
        await _recording.OpenFolderCommand.ExecuteAsync(null);
        Assert.Equal(1, _folder.Opened);
        await _live.StopAsync();
    }

    [AvaloniaFact]
    public async Task Saves_the_file_when_the_video_is_turned_off()
    {
        await StartAsync();
        _recording.ToggleCommand.Execute(null);
        Send();

        _live.ToggleCommand.Execute(null);
        await Eventually.TrueAsync(() => !_recording.IsRecording);

        Assert.Single(Directory.GetFiles(_folder.Path));
        Assert.False(_recording.ToggleCommand.CanExecute(null));
        await _live.StopAsync();
    }

    [AvaloniaFact]
    public async Task Goes_on_when_the_quality_changes()
    {
        await StartAsync();
        _recording.ToggleCommand.Execute(null);
        Send();

        _live.Quality.FrameRate = _live.Quality.FrameRates.Single(c => c.Value == 15);
        await Eventually.TrueAsync(() => _screen.Targets.Count == 2);
        Assert.True(_recording.IsRecording);
        Send();
        await _live.StopAsync();
        await Eventually.TrueAsync(() => !_recording.IsRecording);

        Assert.Single(Directory.GetFiles(_folder.Path));
    }

    [AvaloniaFact]
    public async Task Explains_when_it_cannot_save()
    {
        await StartAsync();
        await File.WriteAllTextAsync(_folder.Path, "no es una carpeta", TestContext.Current.CancellationToken);

        _recording.ToggleCommand.Execute(null);

        Assert.False(_recording.IsRecording);
        Assert.StartsWith(UiText.RecordFailed(string.Empty), _recording.Status, StringComparison.Ordinal);
        File.Delete(_folder.Path);
        await _live.StopAsync();
    }

    private async Task StartAsync()
    {
        _live.ToggleCommand.Execute(null);
        await Eventually.TrueAsync(() => _screen.Targets.Count == 1);
        _screen.Targets[0].Started(_phone);
        await Eventually.TrueAsync(() => _live.Phone is not null);
    }

    private void Send()
    {
        LiveTarget target = _screen.Targets[^1];
        Recording screen = Recording.Portrait;
        target.Packets.Add(new VideoPacket((byte[])[.. screen.Config, .. screen.Frames[0].Data], TimeSpan.FromHours(1), true) { Size = (540, 1200) });
    }
}
