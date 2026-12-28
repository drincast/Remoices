using RemoteDevices.Adb;
using RemoteDevices.Simulation;

namespace RemoteDevices.Scrcpy.Tests;

public sealed class SimulatedAdbTests : ScrcpyContract, IAsyncDisposable
{
    private readonly FakeAdbServer _server = new();

    public SimulatedAdbTests()
    {
        _server.Plug(Phone);
        Adb = new AdbClient(new AdbEndpoint("127.0.0.1", _server.Port));
    }

    protected override AdbClient Adb { get; }

    protected override string Serial => Phone.Serial;

    public ValueTask DisposeAsync() => _server.DisposeAsync();

    [Fact]
    public async Task Frees_the_port_of_this_computer()
    {
        ScrcpySession session = await StartAsync();
        Assert.Single(_server.ForwardedPorts);

        await session.DisposeAsync();

        Assert.Empty(_server.ForwardedPorts);
    }

    [Fact]
    public async Task Frees_the_port_when_it_could_not_start()
    {
        Phone.Video.EncoderError = "x";

        await Assert.ThrowsAsync<ScrcpyException>(() => StartAsync());

        Assert.Empty(_server.ForwardedPorts);
    }

    protected override Task UnplugAsync()
    {
        _server.Unplug(Phone);
        return Task.CompletedTask;
    }
}
