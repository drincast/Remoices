using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using RemoteDevices.Agent.Core;
using RemoteDevices.Agent.Core.Clipboard;
using RemoteDevices.Agent.Tests;
using RemoteDevices.Link;
using RemoteDevices.Link.Identity;
using RemoteDevices.Link.Pairing;
using RemoteDevices.Pc;
using RemoteDevices.Viewer.Text;
using RemoteDevices.Viewer.ViewModels;

namespace RemoteDevices.Viewer.Tests;

public sealed class PcViewModelTests : IDisposable
{
    private readonly StubPcs _pcs = new();
    private readonly PcListViewModel _list;

    public PcViewModelTests()
    {
        _list = new PcListViewModel(_pcs, action => action());
        _list.Add.OpenCommand.Execute(null);
    }

    public void Dispose()
    {
        _list.Add.Dispose();
        _pcs.Dispose();
    }

    [Theory]
    [InlineData("", "12345678", false)]
    [InlineData("192.0.2.5", "1234567", false)]
    [InlineData("192.0.2.5:0", "12345678", false)]
    [InlineData(" 192.0.2.5 ", "1234 5678", true)]
    public void Pairs_only_with_an_address_and_a_whole_code(string address, string code, bool allowed)
    {
        _list.Add.Address = address;
        _list.Add.Code = code;

        Assert.Equal(allowed, _list.Add.PairCommand.CanExecute(null));
    }

    [Fact]
    public async Task Chooses_the_pc_that_was_just_paired()
    {
        _list.Add.Address = "192.0.2.5";
        _list.Add.Code = "1234 5678";

        await _list.Add.PairCommand.ExecuteAsync(null);

        Assert.Equal(["pair 192.0.2.5 12345678"], _pcs.Calls);
        Assert.Equal("Portátil", _list.Selected?.Name);
        Assert.Null(_list.Message);
        Assert.False(_list.Add.IsOpen);
        Assert.Empty(_list.Add.Code);
    }

    [Theory]
    [InlineData(LinkProblem.WrongCode)]
    [InlineData(LinkProblem.Unreachable)]
    public async Task Explains_why_it_could_not_pair_and_drops_the_code(LinkProblem problem)
    {
        _pcs.Error = new LinkException(problem, "failed");
        _list.Add.Address = "192.0.2.5";
        _list.Add.Code = "12345678";

        await _list.Add.PairCommand.ExecuteAsync(null);

        Assert.Equal(UiText.PcFailed(problem, "failed"), _list.Add.Status);
        Assert.True(_list.Add.IsOpen);
        Assert.Equal("192.0.2.5", _list.Add.Address);
        Assert.Empty(_list.Add.Code);
        Assert.Empty(_list.Items);
    }

    [Fact]
    public async Task Closing_the_panel_abandons_the_pairing()
    {
        _pcs.Wait = new TaskCompletionSource().Task;
        _list.Add.Address = "192.0.2.5";
        _list.Add.Code = "12345678";
        Task pairing = _list.Add.PairCommand.ExecuteAsync(null);

        _list.Add.Close();
        await pairing;

        Assert.Empty(_list.Items);
        Assert.False(_list.Add.IsBusy);
    }

    [Fact]
    public async Task Forgets_only_after_asking()
    {
        _pcs.Known.Trust(StubPcs.Peer("Portátil"));
        using var screen = PcSharing.Screen(_pcs, _list.Items[0]);

        screen.AskForgetCommand.Execute(null);
        Assert.Equal(UiText.PcForgetQuestion("Portátil"), screen.Question);
        Assert.Single(_pcs.Known.All);

        await screen.ForgetCommand.ExecuteAsync(null);
        Assert.Empty(_pcs.Known.All);
        Assert.Empty(_list.Items);
        Assert.Equal(UiText.PcsEmpty, _list.Message);
    }

    /// <summary>Con un agente de verdad en este mismo PC: emparejar, conectar, y que él corte.</summary>
    [Fact]
    public async Task Connects_to_a_real_agent_and_says_when_it_hangs_up()
    {
        string folder = Directory.CreateTempSubdirectory("rd-agent").FullName;
        var agentKey = MachineIdentity.Create();
        var viewerKey = MachineIdentity.Create();
        var pairing = new PairingWindow(TimeProvider.System);
        using var host = new AgentHost(new AgentHostOptions
        {
            Name = "Torre",
            Identity = agentKey,
            Peers = new PeerStore(Path.Combine(folder, "peers.json")),
            History = new ConnectionHistory(Path.Combine(folder, "history.jsonl"), TimeProvider.System),
            Pairing = pairing,
            Notice = new AlwaysShown(),
            Log = NullLogger.Instance,
            Port = 0,
            Features = [session => new ClipboardFeature(session, new StubClipboardDevice(), NullLogger.Instance)],
        });
        host.Start();
        var connector = new PcConnector(() => viewerKey, new PeerStore(Path.Combine(folder, "pcs.json")), "Visor", TimeProvider.System);
        pairing.Open();
        TrustedPeer torre = await connector.PairAsync(
            new PcAddress(IPAddress.Loopback.ToString(), host.Port), pairing.Current!.Code, CancellationToken.None);
        using var screen = PcSharing.Screen(connector, new PcViewModel(torre));

        screen.ToggleCommand.Execute(null);
        await Eventually.TrueAsync(() => screen.Picture.Status == UiText.PcWaitingScreen);
        Assert.Equal("Visor", host.ActivePeer);
        host.Cut();
        await Eventually.TrueAsync(() => !screen.IsOn);
        Assert.Equal(UiText.PcFailed(LinkProblem.Closed, string.Empty), screen.Status);

        host.Dispose();
        screen.ToggleCommand.Execute(null);
        await Eventually.TrueAsync(() => !screen.IsOn);
        Assert.Equal(UiText.PcFailed(LinkProblem.Unreachable, string.Empty), screen.Status);
        Directory.Delete(folder, recursive: true);
    }

    private sealed class AlwaysShown : IConnectionNotice
    {
        public bool Show(string peerName) => true;

        public void Hide()
        {
        }
    }
}
