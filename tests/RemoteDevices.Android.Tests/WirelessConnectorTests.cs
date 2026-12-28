using RemoteDevices.Adb;
using RemoteDevices.Adb.Wireless;
using RemoteDevices.Android.Wireless;
using RemoteDevices.Simulation;

namespace RemoteDevices.Android.Tests;

public sealed class WirelessConnectorTests : IAsyncDisposable
{
    private readonly FakeAdbServer _server = new();
    private readonly FakeWireless _phone = new(new FakePhone("SIMULADO02"));
    private readonly AdbClient _adb;
    private readonly WirelessConnector _connector;

    public WirelessConnectorTests()
    {
        _server.Announce(_phone);
        var endpoint = new AdbEndpoint("127.0.0.1", _server.Port);
        _adb = new AdbClient(endpoint);
        _connector = new WirelessConnector(new AdbWireless(endpoint), TimeSpan.FromSeconds(1));
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public ValueTask DisposeAsync() => _server.DisposeAsync();

    [Fact]
    public async Task Pairs_and_connects_with_only_the_code()
    {
        WirelessService pairing = (await _connector.FindAsync(Cancellation)).Single(s => s.Kind == WirelessServiceKind.Pairing);

        Assert.True(await _connector.PairAsync(pairing.Address, "123456", Cancellation));

        AdbDevice device = Assert.Single(await ListAsync());
        Assert.Equal("33\n", await _adb.ExecuteTextAsync(device.Serial, "getprop ro.build.version.sdk", Cancellation));
        Assert.InRange(await _adb.ForwardAsync(device.Serial, "localabstract:prueba", Cancellation), 1, 65535);
    }

    [Fact]
    public async Task Connects_by_address_when_the_network_hides_the_phone()
    {
        _phone.IsAnnounced = false;
        Assert.False(await _connector.PairAsync(_phone.PairingAddress, "123456", Cancellation));

        await _connector.ConnectAsync(_phone.ConnectAddress, Cancellation);

        Assert.Equal(_phone.ConnectAddress, Assert.Single(await ListAsync()).Serial);
        await _connector.DisconnectAsync(_phone.ConnectAddress, Cancellation);
        Assert.Empty(await ListAsync());
    }

    [Fact]
    public async Task Tells_a_wrong_code_from_an_unreachable_phone()
    {
        WirelessException wrong = await Assert.ThrowsAsync<WirelessException>(
            () => _connector.PairAsync(_phone.PairingAddress, "000000", Cancellation));
        WirelessException closed = await Assert.ThrowsAsync<WirelessException>(
            () => _connector.PairAsync(_phone.PairingAddress, "123456", Cancellation));

        Assert.Equal(WirelessProblem.WrongCode, wrong.Problem);
        Assert.Equal(WirelessProblem.Unreachable, closed.Problem);
    }

    private async Task<IReadOnlyList<AdbDevice>> ListAsync()
    {
        await foreach (IReadOnlyList<AdbDevice> list in _adb.TrackDevicesAsync(Cancellation))
        {
            return list;
        }

        return [];
    }
}
