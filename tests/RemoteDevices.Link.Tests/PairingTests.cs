using System.Net;
using System.Net.Sockets;
using RemoteDevices.Link.Identity;
using RemoteDevices.Link.Messages;
using RemoteDevices.Link.Pairing;
using RemoteDevices.Link.Transport;

namespace RemoteDevices.Link.Tests;

public sealed class PairingTests
{
    private readonly ManualTime _time = new();
    private readonly PairingWindow _window;
    private readonly List<PeerId> _trusted = [];

    public PairingTests() => _window = new PairingWindow(_time);

    [Fact]
    public async Task The_right_code_pairs_both_sides()
    {
        _window.Open();

        string name = await PairAsync(_window.Current!.Code);

        Assert.Equal("Agente", name);
        Assert.Equal([Pair.ViewerIdentity.Id], _trusted);
        Assert.Null(_window.Current);
    }

    /// <summary>Los números cambian en cada acuerdo; el código correcto tiene que servir siempre.</summary>
    [Fact]
    public async Task The_right_code_never_fails()
    {
        for (int turn = 0; turn < 12; turn++)
        {
            _window.Open();
            await PairAsync(_window.Current!.Code);
        }

        Assert.Equal(12, _trusted.Count);
    }

    [Fact]
    public async Task Three_wrong_codes_close_the_window()
    {
        _window.Open();
        string wrong = Wrong(_window.Current!.Code);

        for (int left = PairingWindow.MaximumAttempts - 1; left >= 0; left--)
        {
            LinkException error = await Assert.ThrowsAsync<LinkException>(() => PairAsync(wrong));
            Assert.Equal(LinkProblem.WrongCode, error.Problem);
            Assert.Equal(left == 0 ? null : left, _window.Current?.AttemptsLeft);
        }

        Assert.Empty(_trusted);
        LinkException closed = await Assert.ThrowsAsync<LinkException>(() => PairAsync(wrong));
        Assert.Equal(LinkProblem.PairingClosed, closed.Problem);
    }

    [Fact]
    public async Task Hanging_up_halfway_also_spends_an_attempt()
    {
        _window.Open();
        using Pair pair = await Pair.OpenAsync();
        Task agent = Accept(pair);
        pair.Viewer.Write(MessageType.Hello, []);
        pair.Viewer.Expect(MessageType.Welcome);

        pair.Viewer.Dispose();

        await Assert.ThrowsAsync<LinkException>(() => agent);
        Assert.Equal(PairingWindow.MaximumAttempts - 1, _window.Current?.AttemptsLeft);
    }

    [Fact]
    public async Task The_code_expires()
    {
        _window.Open();
        string code = _window.Current!.Code;

        _time.Now += PairingWindow.Duration;

        Assert.Null(_window.Current);
        LinkException error = await Assert.ThrowsAsync<LinkException>(() => PairAsync(code));
        Assert.Equal(LinkProblem.PairingClosed, error.Problem);
    }

    [Fact]
    public async Task A_closed_window_does_not_answer()
    {
        LinkException error = await Assert.ThrowsAsync<LinkException>(() => PairAsync("12345678"));

        Assert.Equal(LinkProblem.PairingClosed, error.Problem);
    }

    [Fact]
    public async Task Only_one_attempt_at_a_time()
    {
        _window.Open();
        using Pair first = await Pair.OpenAsync();
        Task waiting = Accept(first);
        first.Viewer.Write(MessageType.Hello, []);
        first.Viewer.Expect(MessageType.Welcome);

        LinkException error = await Assert.ThrowsAsync<LinkException>(() => PairAsync(_window.Current!.Code));

        Assert.Equal(LinkProblem.Busy, error.Problem);
        first.Viewer.Dispose();
        await Assert.ThrowsAsync<LinkException>(() => waiting);
    }

    /// <summary>
    /// Alguien en medio abre una conexión con cada lado y pasa los mensajes sin tocarlos. Aunque la persona escriba el
    /// código correcto, no sirve, porque cada lado está en una conexión distinta.
    /// </summary>
    [Fact]
    public async Task Someone_in_the_middle_cannot_pass_the_code_along()
    {
        _window.Open();
        MachineIdentity intruder = MachineIdentity.Create();
        using var fakeAgent = new TcpListener(IPAddress.Loopback, 0);
        using var realAgent = new TcpListener(IPAddress.Loopback, 0);
        fakeAgent.Start();
        realAgent.Start();
        CancellationToken stop = TestContext.Current.CancellationToken;

        Task agent = Task.Run(async () =>
        {
            using var pipe = new MessagePipe(SecureChannel.Accept(await realAgent.AcceptSocketAsync(stop), Pair.AgentIdentity));
            pipe.Expect(MessageType.Hello);
            try
            {
                _window.Accept(pipe, Pair.AgentIdentity, "Agente", _trusted.Add);
            }
            catch (LinkException error)
            {
                pipe.Write(MessageType.Refused, new Refused(error.Problem).Write().Span);
                throw;
            }
        }, stop);
        Task middle = Task.Run(async () =>
        {
            using var toViewer = new MessagePipe(SecureChannel.Accept(await fakeAgent.AcceptSocketAsync(stop), intruder));
            using var toAgent = new MessagePipe(SecureChannel.Connect(await Pair.DialAsync((IPEndPoint)realAgent.LocalEndpoint), intruder));
            Task back = Task.Run(() => Copy(toAgent, toViewer), stop);
            Copy(toViewer, toAgent);
            await back;
        }, stop);
        Task<string> viewer = Task.Run(async () =>
        {
            using var pipe = new MessagePipe(SecureChannel.Connect(await Pair.DialAsync((IPEndPoint)fakeAgent.LocalEndpoint), Pair.ViewerIdentity));
            return PairingRequest.Send(pipe, Pair.ViewerIdentity, "Visor", _window.Current!.Code);
        }, stop);

        Assert.Equal(LinkProblem.WrongCode, (await Assert.ThrowsAsync<LinkException>(() => agent)).Problem);
        await Assert.ThrowsAsync<LinkException>(() => viewer);
        await middle;
        Assert.Empty(_trusted);
    }

    [Theory]
    [InlineData("1234 5678", "12345678")]
    [InlineData(" 1234-5678 ", "12345678")]
    [InlineData("1234567", null)]
    [InlineData("1234567a", null)]
    [InlineData("١٢٣٤٥٦٧٨", null)]
    [InlineData(null, null)]
    public void Reads_the_code_as_people_type_it(string? typed, string? expected) => Assert.Equal(expected, PairingCode.Parse(typed));

    [Fact]
    public void Codes_are_eight_digits_and_change()
    {
        string[] codes = [.. Enumerable.Range(0, 50).Select(_ => PairingCode.Create())];

        Assert.All(codes, c => Assert.Equal(c, PairingCode.Parse(PairingCode.Display(c))));
        Assert.True(codes.Distinct().Count() > 45);
    }

    [Fact]
    public void The_code_does_not_slip_into_text()
    {
        _window.Open();

        Assert.DoesNotContain(_window.Current!.Code, _window.Current.ToString(), StringComparison.Ordinal);
    }

    private static string Wrong(string code) => (code[0] == '0' ? '1' : '0') + code[1..];

    private static void Copy(MessagePipe from, MessagePipe to)
    {
        try
        {
            while (true)
            {
                Message message = from.Read();
                to.Write(message.Type, message.Payload.Span);
            }
        }
        catch (LinkException)
        {
            to.Dispose();
        }
    }

    private Task Accept(Pair pair) => Task.Run(() =>
    {
        try
        {
            pair.Agent.Expect(MessageType.Hello);
            _window.Accept(pair.Agent, Pair.AgentIdentity, "Agente", _trusted.Add);
        }
        catch (LinkException error) when (error.Problem != LinkProblem.Closed)
        {
            pair.Agent.Write(MessageType.Refused, new Refused(error.Problem).Write().Span);
            throw;
        }
    });

    private async Task<string> PairAsync(string code)
    {
        using Pair pair = await Pair.OpenAsync();
        Task agent = Accept(pair);
        try
        {
            return await Task.Run(() => PairingRequest.Send(pair.Viewer, Pair.ViewerIdentity, "Visor", code));
        }
        finally
        {
            await agent.ContinueWith(_ => { }, TaskScheduler.Default);
        }
    }

    private sealed class ManualTime : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
