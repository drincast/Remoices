using RemoteDevices.Link.Messages;
using RemoteDevices.Link.Transport;

namespace RemoteDevices.Link.Tests;

public sealed class LinkSessionTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task Measures_the_round_trip_and_the_clocks()
    {
        using Pair pair = await Pair.OpenAsync();
        using var agent = new LinkSession(pair.Agent);
        using var viewer = new LinkSession(pair.Viewer);
        agent.Start(_ => { });
        viewer.Start(_ => { });

        await EventuallyAsync(() => viewer.RoundTrip is not null && agent.RoundTrip is not null);

        // Los dos lados están en el mismo PC: la diferencia de relojes tiene que ser casi nada.
        Assert.InRange(Math.Abs(viewer.ClockOffset.TotalMilliseconds), 0, 50);
    }

    [Fact]
    public async Task Closing_tells_the_other_side_why()
    {
        using Pair pair = await Pair.OpenAsync();
        using var agent = new LinkSession(pair.Agent);
        using var viewer = new LinkSession(pair.Viewer);
        agent.Start(_ => { });
        viewer.Start(_ => { });

        agent.Close(LinkProblem.NotPaired);

        Assert.Equal(LinkProblem.NotPaired, (await viewer.Ended.WaitAsync(Patience, TestContext.Current.CancellationToken)).Problem);
        await Assert.ThrowsAsync<LinkException>(() => agent.SendAsync(MessageType.Ping, default, default, SendPriority.Screen));
        agent.Post(MessageType.Ping, default);
    }

    [Fact]
    public async Task A_silent_peer_is_given_up()
    {
        using Pair pair = await Pair.OpenAsync();
        using var agent = new LinkSession(pair.Agent, TimeSpan.FromMilliseconds(300));
        agent.Start(_ => { });

        await agent.Ended.WaitAsync(Patience, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task A_failure_while_handling_a_message_closes_only_the_connection()
    {
        using Pair pair = await Pair.OpenAsync();
        using var agent = new LinkSession(pair.Agent);
        agent.Start(_ => throw new InvalidOperationException("inesperado"));

        pair.Viewer.Write((MessageType)200, []);

        LinkException reason = await agent.Ended.WaitAsync(Patience, TestContext.Current.CancellationToken);
        Assert.Equal(LinkProblem.Protocol, reason.Problem);
    }

    [Fact]
    public async Task Control_goes_ahead_of_what_is_waiting()
    {
        using Pair pair = await Pair.OpenAsync();
        using var agent = new LinkSession(pair.Agent);
        pair.Viewer.Limit = MessagePipe.SessionLimit;
        byte[] chunk = new byte[1_000_000];
        const MessageType bulk = (MessageType)201;
        const MessageType control = (MessageType)202;
        Task[] sent = [.. Enumerable.Range(0, 40).Select(_ => agent.SendAsync(bulk, chunk, default, SendPriority.Bulk))];
        agent.Post(control, default);

        agent.Start(_ => { });

        int before = 0;
        while (pair.Viewer.Read() is { Type: not control } message)
        {
            before += message.Type == bulk ? 1 : 0;
        }

        Assert.Equal(0, before);
        Assert.False(sent[^1].IsCompleted);
    }

    private static async Task EventuallyAsync(Func<bool> condition)
    {
        for (int turn = 0; turn < 200 && !condition(); turn++)
        {
            await Task.Delay(25);
        }

        Assert.True(condition());
    }
}
