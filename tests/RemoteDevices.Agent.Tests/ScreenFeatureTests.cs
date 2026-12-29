using System.Collections.Concurrent;
using Microsoft.Extensions.Logging.Abstractions;
using RemoteDevices.Agent.Core.Screen;
using RemoteDevices.Core.Diagnostics;
using RemoteDevices.Core.Media;
using RemoteDevices.Link;
using RemoteDevices.Link.Messages;
using RemoteDevices.Link.Messages.Screen;
using RemoteDevices.Pc;

namespace RemoteDevices.Agent.Tests;

public sealed class ScreenFeatureTests : IDisposable
{
    private readonly StubScreens _screens = new();
    private readonly AgentFixture _agent;
    private readonly ConcurrentQueue<ScreenState> _states = new();
    private IReadOnlyList<ScreenInfo> _list = [];

    public ScreenFeatureTests() => _agent = new AgentFixture(session => new ScreenFeature(session, _screens, NullLogger.Instance));

    private static CancellationToken Limit => TestContext.Current.CancellationToken;

    public void Dispose() => _agent.Dispose();

    [Fact]
    public async Task Tells_which_screens_there_are_and_sends_nothing_until_asked()
    {
        using PcConnection connection = await ConnectAsync();

        await AgentFixture.EventuallyAsync(() => _list.Count == 2);
        Assert.Equal(_screens.Screens, _list);
        _screens.Paint(0xFF0000);
        await Task.Delay(200, Limit);
        Assert.Empty(_screens.Opened);
        Assert.Empty(_states);
    }

    [Fact]
    public async Task Sends_the_first_picture_and_then_only_what_changes()
    {
        using PcConnection connection = await ConnectAsync();
        connection.Screen.Show(new StartScreen("one", false, 60));

        VideoPacket first = await NextAsync(connection);
        Assert.True(first.IsKeyFrame);
        Assert.Equal((320, 200), first.Size);
        Assert.Equal([ScreenState.Showing], _states);

        ValueTask<VideoPacket?> next = connection.Screen.ReadAsync(Limit);
        await Task.Delay(600, Limit);
        Assert.False(next.IsCompleted);

        _screens.Paint(0x00FF00);
        VideoPacket second = (await next.AsTask().WaitAsync(TimeSpan.FromSeconds(5), Limit))!.Value;
        Assert.False(second.IsKeyFrame);
        Assert.True(second.Time > first.Time);
    }

    [Fact]
    public async Task Says_the_time_in_the_clock_of_the_viewer()
    {
        using PcConnection connection = await ConnectAsync();
        await AgentFixture.EventuallyAsync(() => connection.RoundTrip is not null);
        TimeSpan before = PcClock.Now;
        connection.Screen.Show(new StartScreen("one", false, 60));

        VideoPacket packet = await NextAsync(connection);

        TimeSpan tolerance = TimeSpan.FromMilliseconds(50);
        Assert.InRange(packet.Time, before - tolerance, PcClock.Now + tolerance);
    }

    [Fact]
    public async Task Changes_screen_and_size_while_showing()
    {
        using PcConnection connection = await ConnectAsync();
        connection.Screen.Show(new StartScreen("one", false, 60));
        await NextAsync(connection);

        connection.Screen.Show(new StartScreen("two", false, 60));
        VideoPacket full = await NextAsync(connection);
        connection.Screen.Show(new StartScreen("two", true, 60));
        VideoPacket half = await NextAsync(connection);

        Assert.Equal((640, 400), full.Size);
        Assert.Equal((320, 200), half.Size);
        Assert.True(full.IsKeyFrame && half.IsKeyFrame);
        Assert.Equal(["one", "two", "two"], _screens.Opened);
    }

    [Fact]
    public async Task Waits_for_a_slow_viewer_instead_of_piling_up_pictures()
    {
        using PcConnection connection = await ConnectAsync();
        connection.Screen.Show(new StartScreen("one", false, 60));

        // Nadie lee: el agente manda unas pocas y se detiene, aunque la pantalla siga cambiando.
        for (uint turn = 1; turn < 30; turn++)
        {
            _screens.Paint(turn * 0x080808);
            await Task.Delay(15, Limit);
        }

        await Task.Delay(300, Limit);
        Assert.Equal(3, connection.Screen.Waiting);
    }

    [Fact]
    public async Task Comes_back_by_itself_after_a_protected_screen()
    {
        using PcConnection connection = await ConnectAsync();
        connection.Screen.Show(new StartScreen("one", false, 60));
        await NextAsync(connection);

        _screens.Refusal = new ScreenUnavailableException(ScreenState.Protected, "Bloqueo.");
        _screens.Break(ScreenState.Protected);
        await AgentFixture.EventuallyAsync(() => _states.Contains(ScreenState.Protected));
        _screens.Refusal = null;

        Assert.True((await NextAsync(connection)).IsKeyFrame);
        Assert.Equal([ScreenState.Showing, ScreenState.Protected, ScreenState.Showing], _states);
    }

    [Fact]
    public async Task A_new_resolution_is_announced_and_shown_without_saying_that_it_failed()
    {
        using PcConnection connection = await ConnectAsync();
        connection.Screen.Show(new StartScreen("one", false, 60));
        await NextAsync(connection);

        _screens.Screens = [new ScreenInfo("one", "Pantalla 1", 800, 600, true)];
        _screens.Break(ScreenState.Showing);

        Assert.Equal((800, 600), (await NextAsync(connection)).Size);
        Assert.Equal(_screens.Screens, _list);
        Assert.DoesNotContain(ScreenState.Failed, _states);
    }

    [Fact]
    public async Task A_no_from_the_person_is_not_asked_again_until_the_viewer_wants_to()
    {
        _screens.Refusal = new ScreenUnavailableException(ScreenState.Denied, "No.");
        using PcConnection connection = await ConnectAsync();
        connection.Screen.Show(new StartScreen("one", false, 60));
        await AgentFixture.EventuallyAsync(() => _states.Contains(ScreenState.Denied));
        await Task.Delay(700, Limit);
        Assert.Single(_screens.Opened);

        _screens.Refusal = null;
        connection.Screen.Show(new StartScreen("one", false, 60));
        await NextAsync(connection);
    }

    [Fact]
    public async Task Reports_the_cursor_apart_from_the_picture()
    {
        var shapes = new ConcurrentQueue<CursorShape>();
        var positions = new ConcurrentQueue<CursorPosition>();
        using PcConnection connection = await ConnectAsync(screen =>
        {
            screen.CursorChanged += shapes.Enqueue;
            screen.CursorMoved += positions.Enqueue;
        });
        connection.Screen.Show(new StartScreen("one", false, 60));

        await AgentFixture.EventuallyAsync(() => !positions.IsEmpty);
        await Task.Delay(100, Limit);

        Assert.Single(shapes);
        Assert.Equal(new CursorPosition(true, 10, 20, 320, 200), Assert.Single(positions));
    }

    [Fact]
    public async Task Confirming_a_picture_that_was_never_sent_ends_the_connection()
    {
        using PcConnection connection = await ConnectAsync();
        connection.Link.Post(MessageType.ScreenFrameShown, new ScreenFrameShown(123).Write());

        LinkException reason = await connection.Ended.WaitAsync(TimeSpan.FromSeconds(5), Limit);

        Assert.Equal(LinkProblem.Closed, reason.Problem);
    }

    [Fact]
    public async Task Stops_looking_at_the_screen_when_the_viewer_leaves()
    {
        PcConnection connection = await ConnectAsync();
        connection.Screen.Show(new StartScreen("one", false, 60));
        await NextAsync(connection);

        connection.Dispose();

        await AgentFixture.EventuallyAsync(() => _agent.Host.ActivePeer is null);
        int opened = _screens.Opened.Count;
        _screens.Break(ScreenState.Showing);
        await Task.Delay(300, Limit);
        Assert.Equal(opened, _screens.Opened.Count);
    }

    private static async Task<VideoPacket> NextAsync(PcConnection connection) =>
        (await connection.Screen.ReadAsync(Limit).AsTask().WaitAsync(TimeSpan.FromSeconds(5), Limit))!.Value;

    private Task<PcConnection> ConnectAsync(Action<PcScreen>? listen = null) => _agent.ConnectAsync(listen: connection =>
    {
        connection.Screen.ScreensChanged += screens => _list = screens;
        connection.Screen.StateChanged += _states.Enqueue;
        listen?.Invoke(connection.Screen);
    });
}
