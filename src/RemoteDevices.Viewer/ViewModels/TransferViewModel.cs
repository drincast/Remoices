using System.Net.Sockets;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RemoteDevices.Adb;
using RemoteDevices.Android.Files;
using RemoteDevices.Viewer.Services;
using RemoteDevices.Viewer.Text;

namespace RemoteDevices.Viewer.ViewModels;

/// <summary>
/// Lleva archivos al móvil, uno detrás de otro. Un APK no se instala hasta que el usuario lo confirma, porque
/// cambia su móvil.
/// </summary>
public sealed partial class TransferViewModel(IPhoneFiles files, IAppInstaller installer, IFilePicker picker) : ObservableObject
{
    private readonly Queue<(DeviceViewModel Phone, OutgoingFile File)> _queue = [];
    private readonly List<OutgoingFile> _apps = [];
    private readonly List<string> _results = [];
    private CancellationTokenSource? _stop;
    private Task _working = Task.CompletedTask;

    /// <summary>Móvil que recibe los archivos. Null si no hay ninguno listo.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSend))]
    [NotifyCanExecuteChangedFor(nameof(PickCommand))]
    public partial DeviceViewModel? Phone { get; set; }

    /// <summary>Lo que hay que confirmar antes de instalar.</summary>
    [ObservableProperty]
    public partial string? Question { get; private set; }

    [ObservableProperty]
    public partial string? Status { get; private set; }

    [ObservableProperty]
    public partial bool IsBusy { get; private set; }

    /// <summary>Parte enviada del archivo actual, de 0 a 100.</summary>
    [ObservableProperty]
    public partial double Percent { get; private set; }

    public bool CanSend => Phone is not null;

    /// <summary>Envía lo que se soltó en la ventana o se eligió en el diálogo.</summary>
    public void Send(IReadOnlyCollection<OutgoingFile> dropped, bool hasFolders = false)
    {
        ArgumentNullException.ThrowIfNull(dropped);
        if (Phone is not { } phone)
        {
            return;
        }

        if (hasFolders)
        {
            _results.Add(UiText.SendOnlyFiles);
            Status = IsBusy ? Status : UiText.SendOnlyFiles;
        }

        _apps.AddRange(dropped.Where(f => f.IsApp));
        Question = _apps.Count == 0 ? null : UiText.InstallQuestion([.. _apps.Select(a => a.Name)], phone.Name);
        Enqueue(phone, dropped.Where(f => !f.IsApp));
    }

    /// <summary>Abandona todo y espera a que el móvil quede limpio.</summary>
    public async Task StopAsync()
    {
        Cancel();
        await _working.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }

    // La pregunta nombra un móvil; con otro elegido, el sí ya no valdría para él.
    partial void OnPhoneChanged(DeviceViewModel? value) => RejectInstall();

    [RelayCommand(CanExecute = nameof(CanSend))]
    private async Task PickAsync()
    {
        IReadOnlyList<OutgoingFile> chosen = await picker.PickAsync();
        if (chosen.Count > 0)
        {
            Send(chosen);
        }
    }

    [RelayCommand]
    private void ConfirmInstall()
    {
        if (Phone is { } phone && Question is not null)
        {
            OutgoingFile[] confirmed = [.. _apps];
            RejectInstall();
            Enqueue(phone, confirmed);
        }
    }

    [RelayCommand]
    private void RejectInstall()
    {
        _apps.Clear();
        Question = null;
    }

    [RelayCommand]
    private void Cancel()
    {
        _queue.Clear();
        _stop?.Cancel();
    }

    private void Enqueue(DeviceViewModel phone, IEnumerable<OutgoingFile> added)
    {
        foreach (OutgoingFile file in added)
        {
            _queue.Enqueue((phone, file));
        }

        if (!IsBusy && _queue.Count > 0)
        {
            _working = WorkAsync();
        }
    }

    private async Task WorkAsync()
    {
        using var stop = new CancellationTokenSource();
        _stop = stop;
        IsBusy = true;
        try
        {
            while (_queue.TryDequeue(out (DeviceViewModel Phone, OutgoingFile File) next))
            {
                Percent = 0;
                Status = UiText.Sending(next.File.Name, next.File.IsApp, _queue.Count);
                _results.Add(await TransferAsync(next.Phone.Serial, next.File, stop.Token));
            }
        }
        finally
        {
            _stop = null;
            IsBusy = false;
            Status = string.Join('\n', _results);
            _results.Clear();
        }
    }

    private async Task<string> TransferAsync(string serial, OutgoingFile file, CancellationToken cancellation)
    {
        try
        {
            await using Stream content = await file.OpenAsync();
            long length = Math.Max(1, content.Length);
            int shown = 0;
            var progress = new Progress<int>(percent => Percent = percent);
            var bytes = new DirectProgress(sent =>
            {
                // Un aviso por cada uno por ciento; con uno por bloque la ventana iría a saltos.
                int percent = (int)(sent * 100 / length);
                if (percent > shown)
                {
                    shown = percent;
                    ((IProgress<int>)progress).Report(percent);
                }
            });
            if (file.IsApp)
            {
                await installer.InstallAsync(serial, content, bytes, cancellation);
                return UiText.Installed(file.Name);
            }

            return UiText.Sent(file.Name, await files.SendAsync(serial, file.Name, content, bytes, cancellation));
        }
        catch (OperationCanceledException)
        {
            return UiText.SendCancelled(file.Name);
        }
        catch (AppInstallException error)
        {
            return UiText.InstallFailed(file.Name, error.Code, error.Message);
        }
        catch (Exception error) when (error is AdbException or IOException or SocketException or UnauthorizedAccessException)
        {
            return UiText.SendFailed(file.Name, cancellation.IsCancellationRequested ? null : error.Message);
        }
    }

    private sealed class DirectProgress(Action<long> report) : IProgress<long>
    {
        public void Report(long value) => report(value);
    }
}
