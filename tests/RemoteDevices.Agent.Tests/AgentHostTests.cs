using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using RemoteDevices.Agent.Core;
using RemoteDevices.Link;
using RemoteDevices.Link.Identity;
using RemoteDevices.Link.Messages;
using RemoteDevices.Link.Transport;
using RemoteDevices.Pc;

namespace RemoteDevices.Agent.Tests;

public sealed class AgentHostTests : IDisposable
{
    private static readonly CancellationToken None = CancellationToken.None;

    private readonly AgentFixture _agent = new();

    [Fact]
    public async Task A_paired_pc_enters_and_the_notice_stays_until_it_leaves()
    {
        using (PcConnection connection = await _agent.ConnectAsync())
        {
            Assert.Equal("Agente", connection.Name);
            Assert.Equal("Visor", _agent.Notice.Showing);
            Assert.Equal("Visor", _agent.Host.ActivePeer);
        }

        await AgentFixture.EventuallyAsync(() => _agent.Host.ActivePeer is null);
        Assert.Null(_agent.Notice.Showing);
        Assert.Equal([HistoryEvent.Paired, HistoryEvent.Connected, HistoryEvent.Disconnected], _agent.Events());
        Assert.NotNull(_agent.History.Latest(1)[0].Duration);
    }

    [Fact]
    public async Task An_unpaired_pc_is_refused()
    {
        var known = new TrustedPeer(_agent.Identity.Id.Value, "Agente", _agent.Address.ToString(), DateTimeOffset.UnixEpoch);

        LinkException error = await Assert.ThrowsAsync<LinkException>(() => _agent.Viewer.ConnectAsync(known, None));

        Assert.Equal(LinkProblem.NotPaired, error.Problem);
        Assert.Null(_agent.Notice.Showing);
        Assert.Equal([HistoryEvent.Refused], _agent.Events());
    }

    [Fact]
    public async Task Copying_the_certificate_without_the_key_does_not_work()
    {
        // Mismo nombre y mismos datos públicos, pero otra clave: para el agente es otro PC.
        TrustedPeer agent = await _agent.PairAsync();
        PcConnector copy = _agent.NewViewer("Visor");

        LinkException error = await Assert.ThrowsAsync<LinkException>(() => copy.ConnectAsync(agent, None));

        Assert.Equal(LinkProblem.NotPaired, error.Problem);
    }

    [Fact]
    public async Task A_wrong_code_pairs_nobody()
    {
        _agent.Pairing.Open();
        string code = _agent.Pairing.Current!.Code;
        string wrong = (code[0] == '0' ? '1' : '0') + code[1..];

        LinkException error = await Assert.ThrowsAsync<LinkException>(() => _agent.Viewer.PairAsync(_agent.Address, wrong, None));

        Assert.Equal(LinkProblem.WrongCode, error.Problem);
        Assert.Empty(_agent.Peers.All);
        Assert.Empty(_agent.Viewer.Known.All);
        Assert.Equal([HistoryEvent.PairingFailed], _agent.Events());
    }

    [Fact]
    public async Task Without_a_code_on_screen_nobody_can_pair()
    {
        LinkException error = await Assert.ThrowsAsync<LinkException>(() => _agent.Viewer.PairAsync(_agent.Address, "12345678", None));

        Assert.Equal(LinkProblem.PairingClosed, error.Problem);
    }

    [Fact]
    public async Task Another_machine_at_the_same_address_is_noticed()
    {
        TrustedPeer peer = await _agent.PairAsync();
        using var other = new AgentFixture();

        LinkException error = await Assert.ThrowsAsync<LinkException>(
            () => _agent.Viewer.ConnectAsync(peer with { Address = other.Address.ToString() }, None));

        Assert.Equal(LinkProblem.WrongMachine, error.Problem);
        Assert.Empty(other.Events());
    }

    [Fact]
    public async Task Without_the_notice_nobody_enters()
    {
        _agent.Notice.CanShow = false;

        LinkException error = await Assert.ThrowsAsync<LinkException>(() => _agent.ConnectAsync());

        Assert.Equal(LinkProblem.NoNotice, error.Problem);
        Assert.DoesNotContain(HistoryEvent.Connected, _agent.Events());
    }

    [Fact]
    public async Task The_person_at_the_controlled_pc_can_cut()
    {
        using PcConnection connection = await _agent.ConnectAsync();

        _agent.Host.Cut();

        LinkException reason = await connection.Ended.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal(LinkProblem.Closed, reason.Problem);
        await AgentFixture.EventuallyAsync(() => _agent.Host.ActivePeer is null);
    }

    [Fact]
    public async Task Revoking_cuts_and_does_not_let_back_in()
    {
        TrustedPeer agent = await _agent.PairAsync();
        using PcConnection connection = await _agent.Viewer.ConnectAsync(agent, None);
        connection.Start();
        Assert.True(PeerId.TryParse(_agent.Peers.All[0].Id, out PeerId viewer));

        _agent.Host.Revoke(viewer);

        LinkException reason = await connection.Ended.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal(LinkProblem.NotPaired, reason.Problem);
        LinkException error = await Assert.ThrowsAsync<LinkException>(() => _agent.Viewer.ConnectAsync(agent, None));
        Assert.Equal(LinkProblem.NotPaired, error.Problem);
        Assert.Contains(HistoryEvent.Revoked, _agent.Events());
    }

    [Fact]
    public async Task Only_one_person_at_a_time()
    {
        using PcConnection first = await _agent.ConnectAsync();

        LinkException error = await Assert.ThrowsAsync<LinkException>(() => _agent.ConnectAsync(_agent.NewViewer("Otro")));

        Assert.Equal(LinkProblem.Busy, error.Problem);
        Assert.Equal("Visor", _agent.Host.ActivePeer);
    }

    [Fact]
    public async Task The_same_pc_can_come_back_after_a_network_cut()
    {
        TrustedPeer peer = await _agent.PairAsync();
        using PcConnection lost = await _agent.Viewer.ConnectAsync(peer, None);
        lost.Start();

        using PcConnection back = await _agent.Viewer.ConnectAsync(peer, None);
        back.Start();

        await lost.Ended.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.False(back.Ended.IsCompleted);
        Assert.Equal("Visor", _agent.Host.ActivePeer);
        Assert.Equal("Visor", _agent.Notice.Showing);
    }

    [Fact]
    public async Task Garbage_at_the_door_does_not_stop_the_agent()
    {
        TrustedPeer peer = await _agent.PairAsync();
        for (int turn = 0; turn < 20; turn++)
        {
            using var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);
            await socket.ConnectAsync(IPAddress.Loopback, _agent.Host.Port, TestContext.Current.CancellationToken);
            await socket.SendAsync(RandomNumberGenerator.GetBytes(200), TestContext.Current.CancellationToken);
            socket.Shutdown(SocketShutdown.Send);
            Assert.Equal(0, await DrainAsync(socket));
        }

        using PcConnection connection = await _agent.Viewer.ConnectAsync(peer, None);
        Assert.Equal("Agente", connection.Name);
    }

    [Fact]
    public async Task A_paired_pc_that_sends_nonsense_is_cut_off()
    {
        MachineIdentity me = MachineIdentity.Create();
        await _agent.PairAsync(_agent.NewViewer("Raro", me));
        foreach (byte type in new byte[] { 0, 1, 4, 99, 255 })
        {
            using MessagePipe pipe = await EnterAsync(me);
            pipe.Write((MessageType)type, RandomNumberGenerator.GetBytes(50));

            // Puede haber un saludo en camino; después, el corte.
            await Assert.ThrowsAsync<LinkException>(() => Task.Run(() =>
            {
                while (true)
                {
                    pipe.Read();
                }
            }, TestContext.Current.CancellationToken));
            await AgentFixture.EventuallyAsync(() => _agent.Host.ActivePeer is null);
        }
    }

    [Fact]
    public async Task Silent_strangers_do_not_take_every_place()
    {
        TrustedPeer peer = await _agent.PairAsync();

        // El sitio de quien se emparejó se libera un poco después de que él lo sepa.
        await AgentFixture.EventuallyAsync(() => _agent.Events().Contains(HistoryEvent.Paired));
        await Task.Delay(200, TestContext.Current.CancellationToken);
        List<Socket> strangers = [];
        try
        {
            for (int index = 0; index < 3; index++)
            {
                var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);
                await socket.ConnectAsync(IPAddress.Loopback, _agent.Host.Port, TestContext.Current.CancellationToken);
                strangers.Add(socket);
            }

            using PcConnection connection = await _agent.Viewer.ConnectAsync(peer, None);
            Assert.Equal("Agente", connection.Name);
        }
        finally
        {
            strangers.ForEach(s => s.Dispose());
        }
    }

    [Fact]
    public async Task Nobody_there_is_told_plainly()
    {
        using var closed = new TcpListener(IPAddress.Loopback, 0);
        closed.Start();
        int port = ((IPEndPoint)closed.LocalEndpoint).Port;
        closed.Stop();

        LinkException error = await Assert.ThrowsAsync<LinkException>(
            () => _agent.Viewer.PairAsync(new PcAddress("127.0.0.1", port), "12345678", None));

        Assert.Equal(LinkProblem.Unreachable, error.Problem);
    }

    [Fact]
    public async Task The_viewer_can_give_up_waiting()
    {
        using var silent = new TcpListener(IPAddress.Loopback, 0);
        silent.Start();
        using var stop = new CancellationTokenSource(200);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _agent.Viewer.PairAsync(new PcAddress("127.0.0.1", ((IPEndPoint)silent.LocalEndpoint).Port), "12345678", stop.Token));
    }

    public void Dispose() => _agent.Dispose();

    private static async Task<int> DrainAsync(Socket socket)
    {
        // Puede contestar con una alerta de TLS antes de colgar; lo que importa es que cuelga.
        byte[] buffer = new byte[256];
        try
        {
            while (await socket.ReceiveAsync(buffer) > 0)
            {
            }
        }
        catch (SocketException)
        {
        }

        return 0;
    }

    private async Task<MessagePipe> EnterAsync(MachineIdentity me)
    {
        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);
        await socket.ConnectAsync(IPAddress.Loopback, _agent.Host.Port);
        return await Task.Run(() =>
        {
            var pipe = new MessagePipe(SecureChannel.Connect(socket, me));
            pipe.Write(MessageType.Hello, new Hello(HelloIntent.Connect, "Raro").Write().Span);
            pipe.Expect(MessageType.Welcome);
            return pipe;
        });
    }
}
