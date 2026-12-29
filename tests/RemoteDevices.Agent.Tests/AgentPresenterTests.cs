using Microsoft.Extensions.Logging.Abstractions;
using RemoteDevices.Agent.Core;
using RemoteDevices.Agent.Core.Files;
using RemoteDevices.Link.Files;
using RemoteDevices.Link.Identity;
using RemoteDevices.Pc;

namespace RemoteDevices.Agent.Tests;

public sealed class AgentPresenterTests : IDisposable
{
    private readonly AgentFixture _agent = new();
    private readonly StubWindow _window = new();
    private readonly AgentPresenter _presenter;

    public AgentPresenterTests() =>
        _presenter = new AgentPresenter(
            _agent.Options,
            _agent.Host,
            _window,
            new AgentFiles(new ReceivedFolder("no se usa"), _agent.Peers, _agent.History, NullLogger.Instance),
            () => ["192.0.2.7"]);

    public void Dispose()
    {
        _presenter.Dispose();
        _agent.Dispose();
    }

    [Fact]
    public async Task Shows_where_it_is_and_the_code_only_while_pairing()
    {
        await AgentFixture.EventuallyAsync(() => _window.View is not null);
        Assert.Contains("192.0.2.7", _window.View!.Machine, StringComparison.Ordinal);
        Assert.Empty(_window.View.Code);

        _presenter.TogglePairing();
        string code = _agent.Pairing.Current!.Code;
        Assert.Equal(code, _window.View.Code.Replace(" ", string.Empty, StringComparison.Ordinal));
        Assert.DoesNotContain(code, _window.View.ToString(), StringComparison.Ordinal);

        _presenter.TogglePairing();
        Assert.Empty(_window.View.Code);
    }

    [Fact]
    public async Task Shows_who_is_connected_and_lets_go_of_it_when_forgotten()
    {
        using PcConnection connection = await _agent.ConnectAsync();
        await AgentFixture.EventuallyAsync(() => _window.View?.Status == AgentText.Connected("Visor"));
        PeerRow row = Assert.Single(_window.View!.Peers);

        _presenter.Forget(row.Id);

        await connection.Ended.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        await AgentFixture.EventuallyAsync(() => _window.View.Peers.Count == 0 && _window.View.Status == AgentText.Waiting);
        Assert.Contains(_window.View.History, line => line.Contains("Se olvidó Visor", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Whoever_is_connected_cannot_get_a_code_to_pair_another_pc()
    {
        TrustedPeer peer = await _agent.PairAsync();
        _presenter.TogglePairing();
        Assert.NotNull(_agent.Pairing.Current);

        using PcConnection connection = await _agent.Viewer.ConnectAsync(peer, TestContext.Current.CancellationToken);
        connection.Start();
        await AgentFixture.EventuallyAsync(() => _window.View?.PairingHelp == AgentText.PairingBlocked);
        _presenter.TogglePairing();

        Assert.Null(_agent.Pairing.Current);
        Assert.Empty(_window.View!.Code);
        _presenter.Cut();
        await AgentFixture.EventuallyAsync(() => _window.View.PairingHelp == AgentText.PairingClosed);
        _presenter.TogglePairing();
        Assert.NotNull(_agent.Pairing.Current);
    }

    [Fact]
    public async Task Cut_ends_the_connection()
    {
        using PcConnection connection = await _agent.ConnectAsync();

        _presenter.Cut();

        await connection.Ended.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        await AgentFixture.EventuallyAsync(() => _agent.Notice.Showing is null);
    }

    [Fact]
    public void Ignores_an_id_that_is_not_one() => _presenter.Forget("../otra cosa");

    private sealed class StubWindow : IAgentWindow
    {
        public AgentView? View { get; private set; }

        public void Update(AgentView view) => View = view;

        public void Run(IAgentActions actions)
        {
        }

        public void Close()
        {
        }

        public bool Show(string peerName) => true;

        public void Hide()
        {
        }

        public void Dispose()
        {
        }
    }
}
