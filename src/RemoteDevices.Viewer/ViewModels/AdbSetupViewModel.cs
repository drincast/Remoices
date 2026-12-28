using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RemoteDevices.Adb;
using RemoteDevices.Adb.Setup;
using RemoteDevices.Viewer.Text;

namespace RemoteDevices.Viewer.ViewModels;

/// <summary>Ofrece bajar adb. No baja nada hasta que el usuario pulsa el botón.</summary>
public sealed partial class AdbSetupViewModel(IAdbInstaller installer, AdbDownload? download, Action installed) : ObservableObject
{
    public string Source { get; } = download is null ? UiText.AdbUnsupported : UiText.AdbSource(download.Address);

    public Uri TermsPage { get; } = AdbDownload.TermsPage;

    [ObservableProperty]
    public partial string? Status { get; private set; }

    private bool CanInstall => installer.IsSupported;

    [RelayCommand(CanExecute = nameof(CanInstall))]
    private async Task InstallAsync()
    {
        Status = UiText.AdbInstalling;
        try
        {
            await installer.InstallAsync();
            Status = null;
            installed();
        }
        catch (Exception error) when (error is AdbException or HttpRequestException or IOException
            or InvalidDataException or UnauthorizedAccessException or OperationCanceledException)
        {
            Status = UiText.AdbInstallFailed(error.Message);
        }
    }
}
