using System.Net.Sockets;
using RemoteDevices.Adb.Wireless;
using RemoteDevices.Simulation;

namespace RemoteDevices.Adb.Tests;

/// <summary>Contrato contra el servidor simulado. Corre en cualquier equipo.</summary>
public sealed class FakeServerTests : AdbClientContract, IAsyncDisposable
{
    private readonly FakeAdbServer _server = new();

    public FakeServerTests()
    {
        _server.Plug(Phone);
        var endpoint = new AdbEndpoint("127.0.0.1", _server.Port);
        Client = new AdbClient(endpoint);
        Wireless = new AdbWireless(endpoint);
    }

    protected override AdbClient Client { get; }

    protected override AdbWireless Wireless { get; }

    protected override string Serial => Phone.Serial;

    public ValueTask DisposeAsync() => _server.DisposeAsync();

    [Fact]
    public async Task Fails_when_there_is_no_server()
    {
        await _server.DisposeAsync();

        await Assert.ThrowsAnyAsync<SocketException>(() => Client.GetServerVersionAsync(Cancellation));
    }

    [Fact]
    public async Task Reports_an_unauthorized_device()
    {
        Phone.State = FakePhoneState.Unauthorized;

        AdbException error = await Assert.ThrowsAsync<AdbException>(
            () => Client.ExecuteTextAsync(Serial, "getprop x", Cancellation));

        Assert.Contains("unauthorized", error.Message, StringComparison.Ordinal);
    }

    protected override Task<string> PrepareWirelessAsync()
    {
        var phone = new FakeWireless(new FakePhone("SIMULADO02")) { IsPaired = true, Code = null };
        _server.Announce(phone);
        return Task.FromResult(phone.ConnectAddress);
    }

    protected override Task DisconnectAsync()
    {
        _server.Unplug(Phone);
        return Task.CompletedTask;
    }
}
