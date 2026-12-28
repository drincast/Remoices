using System.Net.Sockets;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RemoteDevices.Adb;
using RemoteDevices.Scrcpy;
using RemoteDevices.Scrcpy.Control;
using RemoteDevices.Video;
using RemoteDevices.Viewer.Services;
using RemoteDevices.Viewer.Text;
using RemoteDevices.Viewer.Video;

namespace RemoteDevices.Viewer.ViewModels;

/// <summary>Enciende y apaga el video de un móvil, y da acceso a su control mientras está encendido.</summary>
public sealed partial class LiveViewModel : ObservableObject
{
    private readonly ILiveScreen _screen;
    private readonly IPcClipboard _clipboard;
    private CancellationTokenSource? _stop;

    // Lo que pasa fuera del hilo de la ventana. Termina cuando el móvil ya quedó limpio.
    private Task _playing = Task.CompletedTask;

    public LiveViewModel(
        ILiveScreen screen, QualityViewModel quality, PreferencesViewModel preferences, IPcClipboard clipboard, RecordingViewModel recording,
        LiveStatsViewModel stats)
    {
        ArgumentNullException.ThrowIfNull(quality);
        ArgumentNullException.ThrowIfNull(preferences);
        ArgumentNullException.ThrowIfNull(recording);
        (_screen, Quality, Preferences, _clipboard, Recording, Stats) = (screen, quality, preferences, clipboard, recording, stats);
        quality.Changed += (_, _) => Restart();
        preferences.Changed += (_, _) => Restart();
    }

    public QualityViewModel Quality { get; }

    public PreferencesViewModel Preferences { get; }

    public RecordingViewModel Recording { get; }

    public LiveStatsViewModel Stats { get; }

    /// <summary>Móvil que se puede ver. Null si no hay ninguno listo.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ToggleCommand))]
    public partial string? Serial { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOn), nameof(ToggleText))]
    public partial VideoSurface? Surface { get; private set; }

    [ObservableProperty]
    public partial string? Status { get; private set; }

    /// <summary>Para manejar el móvil. Null mientras no haya video.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PressCommand), nameof(PasteCommand))]
    public partial IPhoneControl? Phone { get; private set; }

    /// <summary>El móvil se ve, pero no deja que lo manejen.</summary>
    [ObservableProperty]
    public partial bool IsInputBlocked { get; private set; }

    /// <summary>Algo que no se pudo hacer con el móvil, aunque el video siga bien.</summary>
    [ObservableProperty]
    public partial string? Notice { get; private set; }

    public bool IsOn => Surface is not null;

    public string ToggleText => IsOn ? UiText.LiveStop : UiText.LiveStart;

    private bool CanPress => Phone is not null;

    private bool CanToggle => Serial is not null;

    /// <summary>Apaga el video y espera a que el móvil quede limpio y la grabación guardada.</summary>
    public async Task StopAsync()
    {
        TurnOff(null);
        await Recording.StopAsync().ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        await _playing.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }

    partial void OnSerialChanged(string? value) => TurnOff(null);

    partial void OnPhoneChanged(IPhoneControl? value) => Recording.Phone = value;

    [RelayCommand(CanExecute = nameof(CanToggle))]
    private void Toggle()
    {
        if (IsOn)
        {
            TurnOff(null);
        }
        else
        {
            _ = RunAsync(Serial!);
        }
    }

    [RelayCommand(CanExecute = nameof(CanPress))]
    private void Press(PhoneKey key) => Phone?.Press(key);

    /// <summary>Pega en el móvil. Si no se comparte el portapapeles, pega lo que se copió en el propio móvil.</summary>
    [RelayCommand(CanExecute = nameof(CanPress))]
    private void Paste() => Phone?.Paste(Preferences.ShareClipboard ? ReadClipboardAsync() : Task.FromResult<string?>(null));

    private async Task<string?> ReadClipboardAsync()
    {
        string? text = await _clipboard.ReadAsync();
        text = string.IsNullOrEmpty(text) ? null : text.ReplaceLineEndings("\n"); // Android no usa el salto de línea de Windows
        Notice = text is not null && !IPhoneControl.CanPaste(text) ? UiText.ClipboardTooLong : null;
        return Notice is null ? text : "";
    }

    /// <summary>Lo copiado en el móvil queda copiado en el PC. Si ya era lo mismo, no se toca.</summary>
    private async Task CopyAsync(string text)
    {
        if (await _clipboard.ReadAsync() != text)
        {
            await _clipboard.WriteAsync(text);
        }
    }

    /// <summary>El móvil solo acepta la calidad y lo que se comparte al empezar, así que un cambio vuelve a arrancar el video.
    /// Si se estaba grabando, la grabación sigue.</summary>
    private void Restart()
    {
        if (IsOn)
        {
            Disconnect(null);
            _ = RunAsync(Serial!);
        }
    }

    private void TurnOff(string? status)
    {
        _ = Recording.StopAsync();
        Disconnect(status);
    }

    private void Disconnect(string? status)
    {
        _stop?.Cancel();
        _stop = null;
        Surface = null;
        Phone = null;
        IsInputBlocked = false;
        Notice = null;
        Status = status;
    }

    private async Task RunAsync(string serial)
    {
        using var stop = new CancellationTokenSource();
        var meter = new PlaybackMeter();
        using var surface = new VideoSurface(meter);
        surface.Updated += OnFirstPicture;
        _stop = stop;
        Surface = surface;
        Status = UiText.LiveStarting;
        string? result = null;
        var target = new LiveTarget(
            surface,
            Recording.Packets,
            meter,
            phone => Dispatcher.UIThread.Post(() => Phone = Surface == surface ? phone : Phone),
            () => Dispatcher.UIThread.Post(() => IsInputBlocked |= Surface == surface),
            reason => Dispatcher.UIThread.Post(() => Notice = Surface == surface ? UiText.SoundFailed(reason) : Notice),
            text => Dispatcher.UIThread.Post(() => _ = Surface == surface ? CopyAsync(text) : Task.CompletedTask));
        Task<string?> playing = PlayAfterAsync(_playing, serial, target, stop.Token);
        _playing = playing;
        _ = Stats.RunAsync(serial, Quality.Quality, meter, stop.Token);
        try
        {
            result = UiText.LiveEnded(await playing);
        }
        catch (OperationCanceledException)
        {
            // Lo apagó la persona.
        }
        catch (Exception error) when (error
            is AdbException or ScrcpyException or VideoException or IOException or InvalidDataException or SocketException)
        {
            result = UiText.LiveFailed(error.Message);
        }

        await stop.CancelAsync(); // las mediciones terminan con el video
        if (_stop == stop)
        {
            TurnOff(result);
        }
    }

    /// <summary>
    /// Espera al video anterior: su programa borra el archivo que usa en el móvil al terminar, y si aún está
    /// en eso borraría el nuevo. Corre fuera del hilo de la ventana porque decodificar ocupa varios milisegundos.
    /// </summary>
    private Task<string?> PlayAfterAsync(Task previous, string serial, LiveTarget target, CancellationToken stop)
    {
        ScrcpyOptions options = Quality.Quality.ToOptions() with { ShareClipboard = Preferences.ShareClipboard, Sound = Preferences.Sound };
        return Task.Run(async () =>
        {
            await previous.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            stop.ThrowIfCancellationRequested();
            return await _screen.PlayAsync(serial, options, target, stop).ConfigureAwait(false);
        });
    }

    private void OnFirstPicture(object? sender, EventArgs e)
    {
        ((VideoSurface)sender!).Updated -= OnFirstPicture;
        if (sender == Surface)
        {
            Status = null;
        }
    }
}
