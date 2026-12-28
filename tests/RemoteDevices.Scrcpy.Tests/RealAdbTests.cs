using RemoteDevices.Adb;
using RemoteDevices.Simulation;

namespace RemoteDevices.Scrcpy.Tests;

/// <summary>Sin adb instalado, estas pruebas se omiten.</summary>
public sealed class RealAdbTests : ScrcpyContract, IAsyncLifetime
{
    private readonly RealAdb _adb = new();
    private readonly FakeAdbd _adbd;

    public RealAdbTests()
    {
        _adbd = new FakeAdbd(Phone);
        Adb = new AdbClient(new AdbEndpoint("127.0.0.1", _adb.Port));
    }

    protected override AdbClient Adb { get; }

    protected override string Serial => $"127.0.0.1:{_adbd.Port}";

    public async ValueTask InitializeAsync()
    {
        Assert.SkipWhen(RealAdb.Program is null, "adb no está instalado en este equipo.");
        await _adb.RunAsync("start-server");
        await _adb.RunAsync("connect", Serial);
    }

    public async ValueTask DisposeAsync()
    {
        await _adb.DisposeAsync();
        await _adbd.DisposeAsync();
    }

    protected override Task UnplugAsync() => _adb.RunAsync("disconnect", Serial);
}
