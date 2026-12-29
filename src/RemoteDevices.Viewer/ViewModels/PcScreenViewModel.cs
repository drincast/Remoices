using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RemoteDevices.Link;
using RemoteDevices.Link.Identity;
using RemoteDevices.Link.Messages;
using RemoteDevices.Pc;
using RemoteDevices.Viewer.Text;

namespace RemoteDevices.Viewer.ViewModels;

/// <summary>El PC elegido: se conecta a él, avisa si se corta y permite olvidarlo.</summary>
public sealed partial class PcScreenViewModel(IPcConnector connector, PcClipboardViewModel clipboard, PcTransferViewModel transfers) : ObservableObject, IDisposable
{
    private CancellationTokenSource? _stop;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowHint))]
    [NotifyCanExecuteChangedFor(nameof(ToggleCommand))]
    public partial PcViewModel? Pc { get; set; }

    /// <summary>Hay una conexión abierta o en camino.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ToggleText), nameof(ShowHint))]
    public partial bool IsOn { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowHint))]
    public partial string? Status { get; private set; }

    /// <summary>Pregunta antes de olvidar el PC.</summary>
    [ObservableProperty]
    public partial string? Question { get; private set; }

    /// <summary>La ventana solo muestra el otro PC, a todo lo que da la pantalla.</summary>
    [ObservableProperty]
    public partial bool IsFullScreen { get; set; }

    /// <summary>Su pantalla, mientras hay conexión.</summary>
    public PcPictureViewModel Picture { get; } = new();

    public PcClipboardViewModel Clipboard { get; } = clipboard;

    public PcTransferViewModel Transfers { get; } = transfers;

    public string ToggleText => IsOn ? UiText.Disconnect : UiText.PcConnect;

    public bool ShowHint => Pc is not null && !IsOn && Status is null;

    private bool CanToggle => Pc is not null;

    public void Dispose() => TurnOff(null);

    partial void OnPcChanged(PcViewModel? value)
    {
        TurnOff(null);
        Question = null;
    }

    [RelayCommand(CanExecute = nameof(CanToggle))]
    private void Toggle()
    {
        if (IsOn)
        {
            TurnOff(null);
        }
        else
        {
            _ = RunAsync(Pc!.Peer);
        }
    }

    [RelayCommand]
    private void AskForget() => Question = Pc is null ? null : UiText.PcForgetQuestion(Pc.Name);

    [RelayCommand]
    private void KeepPc() => Question = null;

    [RelayCommand]
    private async Task ForgetAsync()
    {
        if (Pc is { } pc && PeerId.TryParse(pc.Id, out PeerId id))
        {
            Question = null;
            TurnOff(null);

            // Al guardarse, la lista lo quita y deja de estar elegido.
            Status = await PcFailure.TryAsync(() => Task.Run(() => connector.Known.Forget(id)));
        }
    }

    private void TurnOff(string? status)
    {
        _stop?.Cancel();
        _stop = null;
        IsOn = false;
        IsFullScreen = false;
        Status = status;
    }

    private async Task RunAsync(TrustedPeer peer)
    {
        using var stop = new CancellationTokenSource();
        _stop = stop;
        IsOn = true;
        Status = UiText.WirelessConnecting;
        string? result = await PcFailure.TryAsync(async () =>
        {
            using PcConnection connection = await connector.ConnectAsync(peer, stop.Token);
            stop.Token.ThrowIfCancellationRequested();
            Status = null;
            bool isOver = false;
            Transfers.Open(connection.Files, peer.Name);
            connection.KindKnown += kind => Dispatcher.UIThread.Post(() =>
            {
                // Un móvil no comparte el portapapeles ni recibe archivos, así que no se le manda nada de eso.
                if (kind == DeviceKind.Phone)
                {
                    _ = Transfers.CloseAsync(connection.Files);
                }
                else if (!isOver)
                {
                    Clipboard.Open(connection.Clipboard, Picture);
                }
            });
            try
            {
                await Picture.RunAsync(connection, stop.Token);
            }
            finally
            {
                isOver = true;
                Clipboard.Close(connection.Clipboard);
                await Transfers.CloseAsync(connection.Files);
            }
        });
        if (_stop == stop)
        {
            TurnOff(result);
        }
    }
}
