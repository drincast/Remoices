using System.Net.Sockets;
using Org.BouncyCastle.Tls;
using Org.BouncyCastle.Tls.Crypto.Impl.BC;
using RemoteDevices.Link.Identity;

namespace RemoteDevices.Link.Transport;

/// <summary>
/// Conexión cifrada con TLS 1.3 en la que los dos lados demostraron tener su clave. Aún no dice si se confía en el
/// otro: eso lo decide quien la usa, con <see cref="Peer"/>.
/// </summary>
public sealed class SecureChannel : IDisposable
{
    /// <summary>Tiempo total para acordar el cifrado. Corta a quien abre conexiones y no dice nada.</summary>
    internal static readonly TimeSpan HandshakeTimeout = TimeSpan.FromSeconds(10);

    private readonly Socket _socket;
    private readonly TlsProtocol _protocol;

    private SecureChannel(Socket socket, TlsProtocol protocol, PeerId peer, byte[] binding)
    {
        _socket = socket;
        _protocol = protocol;
        Peer = peer;
        Binding = binding;
    }

    /// <summary>Quién está al otro lado.</summary>
    public PeerId Peer { get; }

    /// <summary>
    /// Valor que solo conocen los dos extremos de esta conexión. Quien se ponga en medio tendría dos conexiones y, por
    /// lo tanto, dos valores distintos.
    /// </summary>
    internal byte[] Binding { get; }

    internal Stream Stream => _protocol.Stream;

    /// <summary>Lado del PC controlado. Bloquea el hilo hasta terminar.</summary>
    public static SecureChannel Accept(Socket socket, MachineIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);
        var server = new LinkTlsServer(identity);
        return Open(socket, server.Session, stream =>
        {
            var protocol = new TlsServerProtocol(stream);
            protocol.Accept(server);
            return protocol;
        });
    }

    /// <summary>Lado del visor. Bloquea el hilo hasta terminar.</summary>
    public static SecureChannel Connect(Socket socket, MachineIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);
        var client = new LinkTlsClient(identity);
        return Open(socket, client.Session, stream =>
        {
            var protocol = new TlsClientProtocol(stream);
            protocol.Connect(client);
            return protocol;
        });
    }

    /// <summary>Cuánto se espera al otro. Pasado el límite, la conexión se da por rota.</summary>
    internal void SetTimeouts(TimeSpan read, TimeSpan write)
    {
        _socket.ReceiveTimeout = (int)read.TotalMilliseconds;
        _socket.SendTimeout = (int)write.TotalMilliseconds;
    }

    public void Dispose() => _socket.Dispose();

    private static SecureChannel Open(Socket socket, TlsFacts facts, Func<Stream, TlsProtocol> handshake)
    {
        ArgumentNullException.ThrowIfNull(socket);
        socket.NoDelay = true;
        socket.ReceiveTimeout = socket.SendTimeout = (int)HandshakeTimeout.TotalMilliseconds;
        using var deadline = new Timer(static s => ((Socket)s!).Dispose(), socket, HandshakeTimeout, Timeout.InfiniteTimeSpan);
        try
        {
            TlsProtocol protocol = handshake(new NetworkStream(socket, ownsSocket: true));
            return facts is { Peer: { } peer, Binding: { } binding }
                ? new SecureChannel(socket, protocol, peer, binding)
                : throw new LinkException(LinkProblem.Protocol, "El otro PC no se identificó.");
        }
        catch (Exception error) when (error is IOException or SocketException or ObjectDisposedException)
        {
            // Las fallas de TLS también llegan como IOException.
            socket.Dispose();
            throw new LinkException(
                error is TlsException ? LinkProblem.Protocol : LinkProblem.Unreachable,
                "No se pudo abrir una conexión cifrada con el otro PC.",
                error);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
