using System.Net;
using System.Net.Sockets;
using RemoteDevices.Link.Identity;
using RemoteDevices.Link.Transport;

namespace RemoteDevices.Link.Tests;

/// <summary>Dos lados conectados por la red local, con el cifrado ya acordado.</summary>
internal sealed class Pair : IDisposable
{
    private Pair(MessagePipe agent, MessagePipe viewer)
    {
        Agent = agent;
        Viewer = viewer;
    }

    public MessagePipe Agent { get; }

    public MessagePipe Viewer { get; }

    public static MachineIdentity AgentIdentity { get; } = MachineIdentity.Create();

    public static MachineIdentity ViewerIdentity { get; } = MachineIdentity.Create();

    /// <param name="throughProxy">Altera lo que pasa entre los dos.</param>
    public static async Task<Pair> OpenAsync(Func<IPEndPoint, Task<IPEndPoint>>? throughProxy = null)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var target = (IPEndPoint)listener.LocalEndpoint;
        Task<SecureChannel> agent = Task.Run(async () => SecureChannel.Accept(await listener.AcceptSocketAsync(), AgentIdentity));
        IPEndPoint address = throughProxy is null ? target : await throughProxy(target);
        Task<SecureChannel> viewer = Task.Run(async () => SecureChannel.Connect(await DialAsync(address), ViewerIdentity));
        return new Pair(new MessagePipe(await agent), new MessagePipe(await viewer));
    }

    public static async Task<Socket> DialAsync(IPEndPoint address)
    {
        var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
        await socket.ConnectAsync(address);
        return socket;
    }

    public void Dispose()
    {
        Agent.Dispose();
        Viewer.Dispose();
    }
}
