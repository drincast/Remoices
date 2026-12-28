using Microsoft.Extensions.Logging.Abstractions;
using RemoteDevices.Adb.Setup;
using RemoteDevices.Adb.Wireless;
using RemoteDevices.Simulation;

namespace RemoteDevices.Adb.Tests;

/// <summary>
/// El mismo contrato con el adb real, en un puerto aparte para no tocar el servidor de quien prueba.
/// El móvil sigue siendo simulado. Sin adb instalado, estas pruebas se omiten.
/// </summary>
public sealed class RealAdbTests : AdbClientContract, IAsyncLifetime
{
    private readonly RealAdb _adb = new();
    private readonly AdbEndpoint _endpoint;
    private readonly FakeAdbd _adbd;

    public RealAdbTests()
    {
        _endpoint = new AdbEndpoint("127.0.0.1", _adb.Port);
        _adbd = new FakeAdbd(Phone);
        Client = new AdbClient(_endpoint);
        Wireless = new AdbWireless(_endpoint);
    }

    protected override AdbClient Client { get; }

    protected override AdbWireless Wireless { get; }

    protected override string Serial => $"127.0.0.1:{_adbd.Port}";

    public async ValueTask InitializeAsync()
    {
        Assert.SkipWhen(RealAdb.Program is null, "adb no está instalado en este equipo.");
        var starter = new AdbServerStarter(Client, new AdbLocator(Path.GetTempPath()), _endpoint, NullLogger.Instance);
        await starter.EnsureStartedAsync(Cancellation);
        await _adb.RunAsync("connect", Serial);
    }

    public async ValueTask DisposeAsync()
    {
        await _adb.DisposeAsync();
        await _adbd.DisposeAsync();
    }

    [Fact]
    public async Task Sees_the_permission_being_granted()
    {
        await _adb.RunAsync("disconnect", Serial);
        Phone.State = FakePhoneState.Unauthorized;
        await _adb.RunAsync("connect", Serial);
        await using IAsyncEnumerator<IReadOnlyList<AdbDevice>> lists =
            Client.TrackDevicesAsync(Cancellation).GetAsyncEnumerator(Cancellation);
        await WaitForAsync(lists, AdbDeviceState.Unauthorized);

        Phone.State = FakePhoneState.Online;

        await WaitForAsync(lists, AdbDeviceState.Online);
    }

    protected override async Task<string> PrepareWirelessAsync()
    {
        await _adb.RunAsync("disconnect", Serial);
        return Serial;
    }

    protected override Task DisconnectAsync() => _adb.RunAsync("disconnect", Serial);
}
