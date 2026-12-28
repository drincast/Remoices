using System.Net.Sockets;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RemoteDevices.Adb;
using RemoteDevices.Adb.Wireless;
using RemoteDevices.Android.Wireless;
using RemoteDevices.Viewer.Text;

namespace RemoteDevices.Viewer.ViewModels;

/// <summary>
/// Panel para conectar un móvil por Wi-Fi. Mientras está abierto busca en la red, para que el usuario solo
/// tenga que escribir el código. El código no se guarda ni va al registro.
/// </summary>
public sealed partial class WirelessViewModel(IWirelessConnector connector, TimeSpan? searchPause = null) : ObservableObject, IDisposable
{
    private readonly TimeSpan _searchPause = searchPause ?? TimeSpan.FromSeconds(1);
    private CancellationTokenSource? _open;
    private string _foundPairing = string.Empty;
    private string _foundConnect = string.Empty;

    [ObservableProperty]
    public partial bool IsOpen { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PairCommand))]
    public partial string PairAddress { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PairCommand))]
    public partial string Code { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConnectCommand))]
    public partial string ConnectAddress { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PairCommand), nameof(ConnectCommand))]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    public partial string? Status { get; private set; }

    private bool CanPair => !IsBusy && IsAddress(PairAddress) && CodeDigits.Length == 6;

    private bool CanConnect => !IsBusy && IsAddress(ConnectAddress);

    // El móvil lo muestra a veces separado en dos grupos de tres.
    private string CodeDigits => string.Concat(Code.Where(char.IsAsciiDigit));

    [RelayCommand]
    private void Open()
    {
        if (IsOpen)
        {
            return;
        }

        Code = string.Empty;
        Status = null;
        IsOpen = true;
        _open?.Dispose();
        _open = new CancellationTokenSource();
        _ = SearchAsync(_open.Token);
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

    public Task DisconnectAsync(string serial) => TryAsync(() => connector.DisconnectAsync(serial));

    [RelayCommand(CanExecute = nameof(CanPair))]
    private Task PairAsync() => WorkAsync(UiText.WirelessPairing, async cancellation =>
    {
        bool connected = await connector.PairAsync(PairAddress.Trim(), CodeDigits, cancellation);
        Code = string.Empty;
        return connected ? UiText.WirelessConnected : UiText.WirelessPairedNotFound;
    });

    [RelayCommand(CanExecute = nameof(CanConnect))]
    private Task ConnectAsync() => WorkAsync(UiText.WirelessConnecting, async cancellation =>
    {
        await connector.ConnectAsync(ConnectAddress.Trim(), cancellation);
        return UiText.WirelessConnected;
    });

    private async Task WorkAsync(string doing, Func<CancellationToken, Task<string>> work)
    {
        CancellationToken cancellation = _open?.Token ?? CancellationToken.None;
        IsBusy = true;
        Status = doing;
        try
        {
            string? result = null;
            string? problem = await TryAsync(async () => result = await work(cancellation));
            Status = cancellation.IsCancellationRequested ? null : problem ?? result;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task SearchAsync(CancellationToken cancellation)
    {
        while (!cancellation.IsCancellationRequested)
        {
            await TryAsync(async () => Offer(await connector.FindAsync(cancellation)));
            await Task.Delay(_searchPause, cancellation).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
        }
    }

    /// <summary>Escribe las direcciones encontradas, sin pisar lo que haya escrito el usuario.</summary>
    private void Offer(IReadOnlyList<WirelessService> services)
    {
        PairAddress = Choose(PairAddress, ref _foundPairing, WirelessServiceKind.Pairing);
        ConnectAddress = Choose(ConnectAddress, ref _foundConnect, WirelessServiceKind.Connect);

        string Choose(string current, ref string offered, WirelessServiceKind kind)
        {
            string found = services.FirstOrDefault(s => s.Kind == kind)?.Address ?? string.Empty;
            if (current.Length > 0 && current != offered)
            {
                return current;
            }

            offered = found;
            return found;
        }
    }

    /// <summary>Devuelve el problema en palabras del usuario, o nada si salió bien.</summary>
    private static async Task<string?> TryAsync(Func<Task> work)
    {
        try
        {
            await work();
            return null;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (WirelessException error)
        {
            return UiText.WirelessFailed(error.Problem, error.Message);
        }
        catch (Exception error) when (error is AdbException or IOException or SocketException)
        {
            return UiText.WirelessFailed(WirelessProblem.Other, error.Message);
        }
    }

    private static bool IsAddress(string text)
    {
        string address = text.Trim();
        int colon = address.LastIndexOf(':');
        return colon > 0
            && Uri.CheckHostName(address[..colon].Trim('[', ']')) != UriHostNameType.Unknown
            && ushort.TryParse(address[(colon + 1)..], out ushort port) && port > 0;
    }
}
