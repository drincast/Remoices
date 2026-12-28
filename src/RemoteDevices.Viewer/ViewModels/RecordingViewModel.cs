using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RemoteDevices.Core.Media;
using RemoteDevices.Scrcpy.Control;
using RemoteDevices.Video.Recorder;
using RemoteDevices.Viewer.Services;
using RemoteDevices.Viewer.Text;

namespace RemoteDevices.Viewer.ViewModels;

/// <summary>Graba en un archivo lo que se ve y se oye del móvil.</summary>
public sealed partial class RecordingViewModel(SessionRecorder recorder, IVideoFolder folder, TimeProvider clock) : ObservableObject
{
    private static readonly TimeSpan _tick = TimeSpan.FromSeconds(1);

    /// <summary>Donde quedan los videos.</summary>
    public string Folder => folder.Path;

    /// <summary>Quien recibe lo que envía el móvil, se esté grabando o no.</summary>
    public IPacketSink Packets => recorder;

    /// <summary>Móvil en vivo. Null si no hay video que grabar.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ToggleCommand))]
    public partial IPhoneControl? Phone { get; set; }

    /// <summary>Nombre del móvil, para el nombre del archivo.</summary>
    public string DeviceName { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ToggleText))]
    [NotifyCanExecuteChangedFor(nameof(ToggleCommand))]
    public partial bool IsRecording { get; private set; }

    /// <summary>Lo que lleva grabado, si se guardó, o por qué falló.</summary>
    [ObservableProperty]
    public partial string? Status { get; private set; }

    /// <summary>Hay una grabación que mostrar en la carpeta.</summary>
    [ObservableProperty]
    public partial bool HasSaved { get; private set; }

    public string ToggleText => IsRecording ? UiText.RecordStop : UiText.RecordStart;

    private bool CanToggle => IsRecording || Phone is not null;

    /// <summary>Termina cuando el archivo está listo. No necesita el hilo de la ventana, que puede estar cerrándose.</summary>
    public Task StopAsync() => recorder.StopAsync();

    [RelayCommand(CanExecute = nameof(CanToggle))]
    private void Toggle()
    {
        if (IsRecording)
        {
            _ = recorder.StopAsync();
        }
        else
        {
            _ = RecordAsync();
        }
    }

    [RelayCommand]
    private Task OpenFolderAsync() => folder.OpenAsync();

    private async Task RecordAsync()
    {
        Task<RecordingResult> recording;
        try
        {
            Directory.CreateDirectory(folder.Path);
            recording = recorder.Start(Path.Combine(folder.Path, FileNames.For(DeviceName, clock.GetLocalNow(), "mp4")));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Status = UiText.RecordFailed(error.Message);
            return;
        }

        IsRecording = true;
        HasSaved = false;
        Phone?.Refresh(); // sin esto habría que esperar hasta diez segundos por un fotograma completo
        long start = clock.GetTimestamp();
        while (!recording.IsCompleted)
        {
            Status = UiText.Recording(clock.GetElapsedTime(start));
            await Task.WhenAny(recording, Task.Delay(_tick, clock));
        }

        RecordingResult result = await recording;
        Status = UiText.Recorded(result.Files.Count, result.Error);
        HasSaved = result.Files.Count > 0;
        IsRecording = false;
    }
}
