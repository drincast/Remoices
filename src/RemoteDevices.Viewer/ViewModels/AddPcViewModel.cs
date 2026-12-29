using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RemoteDevices.Link.Identity;
using RemoteDevices.Link.Pairing;
using RemoteDevices.Pc;
using RemoteDevices.Viewer.Text;

namespace RemoteDevices.Viewer.ViewModels;

/// <summary>Panel para emparejarse con otro PC. El código no se guarda ni va al registro.</summary>
public sealed partial class AddPcViewModel(IPcConnector connector) : ObservableObject, IDisposable
{
    private CancellationTokenSource? _open;

    /// <summary>Se emparejó con este PC.</summary>
    public event EventHandler<TrustedPeer>? Paired;

    [ObservableProperty]
    public partial bool IsOpen { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PairCommand))]
    public partial string Address { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PairCommand))]
    public partial string Code { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PairCommand))]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    public partial string? Status { get; private set; }

    private bool CanPair => !IsBusy && PcAddress.TryParse(Address, out _) && PairingCode.Parse(Code) is not null;

    [RelayCommand]
    private void Open()
    {
        if (!IsOpen)
        {
            _open?.Dispose();
            _open = new CancellationTokenSource();
            Status = null;
            IsOpen = true;
        }
    }

    /// <summary>Cierra el panel y abandona lo que estuviera en marcha.</summary>
    [RelayCommand]
    public void Close()
    {
        if (IsOpen)
        {
            _open!.Cancel();
            Code = string.Empty;
            IsOpen = false;
        }
    }

    public void Dispose()
    {
        Close();
        _open?.Dispose();
    }

    [RelayCommand(CanExecute = nameof(CanPair))]
    private async Task PairAsync()
    {
        CancellationToken cancellation = _open?.Token ?? CancellationToken.None;
        _ = PcAddress.TryParse(Address, out PcAddress address);
        string code = PairingCode.Parse(Code)!;
        IsBusy = true;
        Status = UiText.WirelessPairing;
        TrustedPeer? peer = null;
        string? problem = await PcFailure.TryAsync(async () => peer = await connector.PairAsync(address, code, cancellation));
        IsBusy = false;

        // Un código falla o acierta una vez: nunca sirve dejarlo escrito.
        Code = string.Empty;
        Status = problem;
        if (peer is not null)
        {
            Address = string.Empty;
            Close();
            Paired?.Invoke(this, peer);
        }
    }
}
