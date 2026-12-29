using System.ComponentModel;
using System.Net.Sockets;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Remoices.Adb;
using Remoices.Android.Screen;
using Remoices.Viewer.Services;
using Remoices.Viewer.Text;
using Remoices.Viewer.Toolkit;

namespace Remoices.Viewer.ViewModels;

/// <summary>La pantalla del móvil elegido.</summary>
public sealed partial class ScreenViewModel : ObservableObject
{
    private readonly IUiToolkit _toolkit;
    private readonly IScreenshotService _screenshots;
    private readonly IImageSaver _saver;
    private readonly TimeProvider _clock;
    private byte[]? _png;
    private string? _imageName;

    public ScreenViewModel(
        IUiToolkit toolkit, LiveViewModel live, TransferViewModel transfers, IScreenshotService screenshots, IImageSaver saver, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(live);
        ArgumentNullException.ThrowIfNull(transfers);
        (_toolkit, Live, Transfers) = (toolkit, live, transfers);
        (_screenshots, _saver, _clock) = (screenshots, saver, clock);
        live.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(ShowHint));
            OnPropertyChanged(nameof(ShowImage));
        };
    }

    /// <summary>El video de la pantalla. Mientras está encendido, tapa la última captura.</summary>
    public LiveViewModel Live { get; }

    /// <summary>Los archivos que se llevan al móvil.</summary>
    public TransferViewModel Transfers { get; }

    [ObservableProperty]
    public partial DeviceViewModel? Device { get; set; }

    /// <summary>La última captura, como la entiende la vista.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowHint), nameof(ShowImage))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial IDisposable? Image { get; private set; }

    /// <summary>Resultado de la última acción, o el error si falló.</summary>
    [ObservableProperty]
    public partial string? Status { get; private set; }

    public bool ShowHint => CanCapture && Image is null && !Live.IsOn && Live.Status is null;

    public bool ShowImage => CanCapture && Image is not null && !Live.IsOn && Live.Status is null;

    private bool CanCapture => Device is { IsReady: true };

    private bool CanSave => Image is not null;

    partial void OnDeviceChanged(DeviceViewModel? oldValue, DeviceViewModel? newValue)
    {
        oldValue?.PropertyChanged -= OnDeviceUpdated;
        newValue?.PropertyChanged += OnDeviceUpdated;
        Show(null, null, null);
        Status = null;
        RefreshAvailability();
    }

    private void OnDeviceUpdated(object? sender, PropertyChangedEventArgs e) => RefreshAvailability();

    private void RefreshAvailability()
    {
        Live.Recording.DeviceName = Device?.Name ?? string.Empty;
        Live.Serial = CanCapture ? Device!.Serial : null;
        Transfers.Phone = CanCapture ? Device : null;
        OnPropertyChanged(nameof(ShowHint));
        OnPropertyChanged(nameof(ShowImage));
        CaptureCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanCapture))]
    private async Task CaptureAsync()
    {
        DeviceViewModel device = Device!;
        Status = UiText.Capturing;
        string? result = null;
        try
        {
            byte[] png = await _screenshots.CaptureAsync(device.Serial);
            if (Device == device)
            {
                Show(_toolkit.OpenImage(png), png, FileNames.For(device.Name, _clock.GetLocalNow(), "png"));
                result = Live.IsOn ? UiText.CapturedWhileLive : null;
            }
        }
        catch (Exception error) when (error is AdbException or IOException or SocketException)
        {
            result = UiText.CaptureFailed(error.Message);
        }
        catch (InvalidDataException)
        {
            result = UiText.InvalidImage;
        }

        if (Device == device)
        {
            Status = result;
        }
    }

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        try
        {
            string? path = await _saver.SaveAsync(_imageName!, _png!);
            Status = path is null ? null : UiText.Saved(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Status = UiText.SaveFailed(error.Message);
        }
    }

    private void Show(IDisposable? image, byte[]? png, string? name)
    {
        IDisposable? previous = Image;
        (_png, _imageName) = (png, name);
        Image = image;
        previous?.Dispose();
    }
}
