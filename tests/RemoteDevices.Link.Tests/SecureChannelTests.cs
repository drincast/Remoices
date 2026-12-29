using System.Net;
using System.Net.Sockets;
using System.Text;
using RemoteDevices.Link.Messages;
using RemoteDevices.Link.Transport;

namespace RemoteDevices.Link.Tests;

public sealed class SecureChannelTests
{
    private static readonly byte[] Secret = Encoding.UTF8.GetBytes("esto no debe verse en la red");

    [Fact]
    public async Task Each_side_knows_who_the_other_is()
    {
        using Pair pair = await Pair.OpenAsync();

        Assert.Equal(Pair.ViewerIdentity.Id, pair.Agent.Peer);
        Assert.Equal(Pair.AgentIdentity.Id, pair.Viewer.Peer);
        Assert.Equal(pair.Agent.Channel.Binding, pair.Viewer.Channel.Binding);
    }

    [Fact]
    public async Task Messages_arrive_whole_in_both_directions()
    {
        using Pair pair = await Pair.OpenAsync();
        pair.Agent.Limit = pair.Viewer.Limit = MessagePipe.SessionLimit;
        byte[] big = new byte[3_000_000];
        Random.Shared.NextBytes(big);

        Task sending = Task.Run(() => pair.Agent.Write(MessageType.Ping, [1, 2], big), TestContext.Current.CancellationToken);
        Message received = pair.Viewer.Read();
        await sending;
        pair.Viewer.Write(MessageType.Pong, []);

        Assert.Equal([1, 2, .. big], received.Payload.ToArray());
        Assert.Equal(MessageType.Pong, pair.Agent.Read().Type);
    }

    [Fact]
    public async Task Nothing_readable_travels()
    {
        using var proxy = new MeddlingProxy();
        using Pair pair = await Pair.OpenAsync(proxy.StartAsync);

        pair.Viewer.Write(MessageType.Ping, Secret);
        Assert.Equal(Secret, pair.Agent.Read().Payload.ToArray());

        byte[] seen;
        lock (proxy.Seen)
        {
            seen = [.. proxy.Seen.SelectMany(r => r)];
        }

        Assert.Equal(-1, seen.AsSpan().IndexOf(Secret));
        Assert.Equal(-1, seen.AsSpan().IndexOf(Secret.AsSpan(0, 8)));
    }

    [Fact]
    public async Task Altered_data_breaks_the_connection()
    {
        using var proxy = new MeddlingProxy();
        using Pair pair = await Pair.OpenAsync(proxy.StartAsync);
        proxy.FromViewer = record =>
        {
            record[^20] ^= 1;
            return [record];
        };

        pair.Viewer.Write(MessageType.Ping, Secret);

        Assert.Equal(LinkProblem.Closed, Assert.Throws<LinkException>(() => pair.Agent.Read()).Problem);
    }

    [Fact]
    public async Task Repeated_data_is_not_accepted_twice()
    {
        using var proxy = new MeddlingProxy();
        using Pair pair = await Pair.OpenAsync(proxy.StartAsync);
        proxy.FromViewer = record => [record, record];

        pair.Viewer.Write(MessageType.Ping, Secret);

        Assert.Equal(Secret, pair.Agent.Read().Payload.ToArray());
        Assert.Equal(LinkProblem.Closed, Assert.Throws<LinkException>(() => pair.Agent.Read()).Problem);
    }

    [Fact]
    public async Task Missing_data_is_noticed()
    {
        using var proxy = new MeddlingProxy();
        using Pair pair = await Pair.OpenAsync(proxy.StartAsync);
        int count = 0;
        proxy.FromViewer = record => count++ == 0 ? [] : [record];

        pair.Viewer.Write(MessageType.Ping, Secret);
        pair.Viewer.Write(MessageType.Ping, Secret);

        Assert.Equal(LinkProblem.Closed, Assert.Throws<LinkException>(() => pair.Agent.Read()).Problem);
    }

    [Fact]
    public async Task A_recording_of_an_earlier_connection_is_useless()
    {
        using var proxy = new MeddlingProxy();
        using (Pair pair = await Pair.OpenAsync(proxy.StartAsync))
        {
            pair.Viewer.Write(MessageType.Ping, Secret);
            pair.Agent.Read();
        }

        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        Task<SecureChannel> agent = Task.Run(
            async () => SecureChannel.Accept(await listener.AcceptSocketAsync(), Pair.AgentIdentity), TestContext.Current.CancellationToken);
        using Socket replay = await Pair.DialAsync((IPEndPoint)listener.LocalEndpoint);
        foreach (byte[] record in proxy.Seen)
        {
            try
            {
                await replay.SendAsync(record);
            }
            catch (SocketException)
            {
                break;
            }
        }

        await Assert.ThrowsAsync<LinkException>(() => agent);
    }

    [Theory]
    [InlineData("GET / HTTP/1.1\r\n\r\n")]
    [InlineData("\u0016\u0003\u0001\u007f\u007f")]
    [InlineData("")]
    public async Task Whoever_does_not_speak_tls_is_rejected(string sent)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        Task<SecureChannel> agent = Task.Run(
            async () => SecureChannel.Accept(await listener.AcceptSocketAsync(), Pair.AgentIdentity), TestContext.Current.CancellationToken);
        using Socket stranger = await Pair.DialAsync((IPEndPoint)listener.LocalEndpoint);
        await stranger.SendAsync(Encoding.Latin1.GetBytes(sent));
        stranger.Shutdown(SocketShutdown.Send);

        await Assert.ThrowsAsync<LinkException>(() => agent);
    }

    [Fact]
    public async Task A_stranger_cannot_ask_for_memory()
    {
        using Pair pair = await Pair.OpenAsync();

        pair.Viewer.Write(MessageType.Hello, new byte[MessagePipe.GreetingLimit + 1]);

        Assert.Equal(LinkProblem.Protocol, Assert.Throws<LinkException>(() => pair.Agent.Read()).Problem);
    }
}
