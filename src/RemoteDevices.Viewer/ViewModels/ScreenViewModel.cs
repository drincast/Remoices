using System.ComponentModel;
using System.Globalization;
using System.Net.Sockets;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RemoteDevices.Adb;
using RemoteDevices.Android.Screen;
using RemoteDevices.Core;
using RemoteDevices.Viewer.Services;
using RemoteDevices.Viewer.Text;

namespace RemoteDevices.Viewer.ViewModels;

/// <summary>La pantalla del móvil elegido.</summary>
public sealed partial class ScreenViewModel : ObservableObject
{
    private readonly IScreenshotService _screenshots;
    private readonly IImageSaver _saver;
    private readonly TimeProvider _clock;
    private byte[]? _png;
    private string? _imageName;

    public ScreenViewModel(
        LiveViewModel live, TransferViewModel transfers, IScreenshotService screenshots, IImageSaver saver, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(live);
        ArgumentNullException.ThrowIfNull(transfers);
        (Live, Transfers, _screenshots, _saver, _clock) = (live, transfers, screenshots, saver, clock);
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

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowHint), nameof(ShowImage))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial Bitmap? Image { get; private set; }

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
                Show(new Bitmap(new MemoryStream(png)), png, SuggestName(device.Name));
                result = Live.IsOn ? UiText.CapturedWhileLive : null;
            }
        }
        catch (Exception error) when (error is AdbException or IOException or SocketException)
        {
            result = UiText.CaptureFailed(error.Message);
        }
        catch (ArgumentException)
        {
            result = UiText.InvalidImage; // así avisa Avalonia de un PNG dañado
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

    private void Show(Bitmap? image, byte[]? png, string? name)
    {
        Bitmap? previous = Image;
        (_png, _imageName) = (png, name);
        Image = image;
        previous?.Dispose();
    }

    private string SuggestName(string deviceName)
    {
        // Solo caracteres válidos en Windows y Linux.
        string safe = string.Concat(deviceName.Select(c => char.IsLetterOrDigit(c) ? c : '-'));
        return string.Create(CultureInfo.InvariantCulture, $"{ProductInfo.Name}_{safe}_{_clock.GetLocalNow():yyyyMMdd-HHmmss}.png");
    }
}
