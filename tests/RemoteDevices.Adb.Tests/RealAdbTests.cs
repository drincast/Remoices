using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Logging.Abstractions;
using RemoteDevices.Adb.Setup;
using RemoteDevices.Simulation;

namespace RemoteDevices.Adb.Tests;

/// <summary>
/// El mismo contrato con el adb real, en un puerto aparte para no tocar el servidor de quien prueba.
/// El móvil sigue siendo simulado. Sin adb instalado, estas pruebas se omiten.
/// </summary>
public sealed class RealAdbTests : AdbClientContract, IAsyncLifetime
{
    private static readonly string? Adb = new AdbLocator(Path.GetTempPath()).Find();

    private readonly AdbEndpoint _endpoint = new("127.0.0.1", FindFreePort());
    private readonly FakeAdbd _adbd;

    public RealAdbTests()
    {
        _adbd = new FakeAdbd(Phone);
        Client = new AdbClient(_endpoint);
    }

    protected override AdbClient Client { get; }

    protected override string Serial => $"127.0.0.1:{_adbd.Port}";

    public async ValueTask InitializeAsync()
    {
        Assert.SkipWhen(Adb is null, "adb no está instalado en este equipo.");
        var starter = new AdbServerStarter(Client, new AdbLocator(Path.GetTempPath()), _endpoint, NullLogger.Instance);
        await starter.EnsureStartedAsync(Cancellation);
        await RunAdbAsync("connect", Serial);
    }

    public async ValueTask DisposeAsync()
    {
        if (Adb is not null)
        {
            await RunAdbAsync("kill-server");
        }

        await _adbd.DisposeAsync();
    }

    [Fact]
    public async Task Sees_the_permission_being_granted()
    {
        await RunAdbAsync("disconnect", Serial);
        Phone.State = FakePhoneState.Unauthorized;
        await RunAdbAsync("connect", Serial);
        await using IAsyncEnumerator<IReadOnlyList<AdbDevice>> lists =
            Client.TrackDevicesAsync(Cancellation).GetAsyncEnumerator(Cancellation);
        await WaitForAsync(lists, AdbDeviceState.Unauthorized);

        Phone.State = FakePhoneState.Online;

        await WaitForAsync(lists, AdbDeviceState.Online);
    }

    protected override Task DisconnectAsync() => RunAdbAsync("disconnect", Serial);

    private static int FindFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private async Task RunAdbAsync(params string[] arguments)
    {
        string[] all = ["-P", _endpoint.Port.ToString(CultureInfo.InvariantCulture), .. arguments];
        using Process process = Process.Start(new ProcessStartInfo(Adb!, all) { RedirectStandardOutput = true })!;
        await process.WaitForExitAsync(CancellationToken.None);
    }
}
