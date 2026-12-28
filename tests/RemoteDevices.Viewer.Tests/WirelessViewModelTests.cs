using RemoteDevices.Adb.Wireless;
using RemoteDevices.Viewer.Text;
using RemoteDevices.Viewer.ViewModels;

namespace RemoteDevices.Viewer.Tests;

public sealed class WirelessViewModelTests : IDisposable
{
    private readonly StubWireless _connector = new();
    private readonly WirelessViewModel _panel;

    public WirelessViewModelTests()
    {
        _panel = new WirelessViewModel(_connector, TimeSpan.FromMilliseconds(10));
        _panel.OpenCommand.Execute(null);
    }

    public void Dispose() => _panel.Dispose();

    [Theory]
    [InlineData("", "123456", false)]
    [InlineData("192.168.1.20", "123456", false)]
    [InlineData("192.168.1.20:0", "123456", false)]
    [InlineData("192.168.1.20:37001", "12345", false)]
    [InlineData(" 192.168.1.20:37001 ", "123 456", true)]
    public void Pairs_only_with_a_complete_address_and_code(string address, string code, bool allowed)
    {
        _panel.PairAddress = address;
        _panel.Code = code;

        Assert.Equal(allowed, _panel.PairCommand.CanExecute(null));
    }

    [Fact]
    public async Task Forgets_the_code_after_using_it()
    {
        _panel.PairAddress = "192.168.1.20:37001";
        _panel.Code = "123456";

        await _panel.PairCommand.ExecuteAsync(null);

        Assert.Empty(_panel.Code);
        Assert.Equal(UiText.WirelessConnected, _panel.Status);
    }

    [Fact]
    public async Task Asks_for_the_other_address_when_the_phone_is_not_on_the_network()
    {
        _connector.IsFoundAfterPairing = false;
        _panel.PairAddress = "192.168.1.20:37001";
        _panel.Code = "123456";

        await _panel.PairCommand.ExecuteAsync(null);

        Assert.Equal(UiText.WirelessPairedNotFound, _panel.Status);
    }

    [Theory]
    [InlineData(WirelessProblem.Unreachable)]
    [InlineData(WirelessProblem.NotPaired)]
    public async Task Explains_what_went_wrong(WirelessProblem problem)
    {
        _connector.Error = new WirelessException(problem, "failed");
        _panel.ConnectAddress = "192.168.1.20:41001";

        await _panel.ConnectCommand.ExecuteAsync(null);

        Assert.Equal(UiText.WirelessFailed(problem, "failed"), _panel.Status);
        Assert.True(_panel.ConnectCommand.CanExecute(null));
    }

    [Fact]
    public async Task Follows_the_network_but_keeps_what_the_user_wrote()
    {
        _panel.ConnectAddress = "10.0.0.1:5555";
        _connector.Services = Announce("192.0.2.1");
        await Eventually.TrueAsync(() => _panel.PairAddress == "192.0.2.1:1");

        _connector.Services = Announce("192.0.2.2");
        await Eventually.TrueAsync(() => _panel.PairAddress == "192.0.2.2:1");

        Assert.Equal("10.0.0.1:5555", _panel.ConnectAddress);
    }

    [Fact]
    public async Task Closing_abandons_the_work()
    {
        _connector.Wait = new TaskCompletionSource().Task;
        _panel.ConnectAddress = "192.168.1.20:41001";
        Task work = _panel.ConnectCommand.ExecuteAsync(null);
        Assert.True(_panel.IsBusy);

        _panel.CloseCommand.Execute(null);
        await work;

        Assert.False(_panel.IsBusy);
        Assert.Null(_panel.Status);
    }

    private static WirelessService[] Announce(string host) =>
    [
        new("adb-A", WirelessServiceKind.Pairing, host + ":1"),
        new("adb-A", WirelessServiceKind.Connect, host + ":2"),
    ];
}
