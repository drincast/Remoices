using System.Net.Sockets;
using RemoteDevices.Link;
using RemoteDevices.Link.Identity;
using RemoteDevices.Link.Messages;
using RemoteDevices.Link.Pairing;
using RemoteDevices.Link.Transport;

namespace RemoteDevices.Pc;

public interface IPcConnector
{
    /// <summary>PC con los que ya se emparejó este.</summary>
    PeerStore Known { get; }

    /// <summary>Se empareja con otro PC y lo guarda.</summary>
    /// <exception cref="LinkException">No se pudo, y por qué.</exception>
    Task<TrustedPeer> PairAsync(PcAddress address, string code, CancellationToken cancellation);

    /// <summary>Abre la conexión con un PC emparejado.</summary>
    /// <exception cref="LinkException">No se pudo, y por qué.</exception>
    Task<PcConnection> ConnectAsync(TrustedPeer peer, CancellationToken cancellation);
}

/// <summary>Habla con el agente del otro PC. Antes de decirle nada comprueba que sea el que se emparejó.</summary>
/// <param name="identity">Clave de este PC. Se pide solo al hablar con otro: quien usa solo el móvil no la necesita.</param>
/// <param name="known">PC emparejados.</param>
/// <param name="name">Nombre con el que se presenta.</param>
/// <param name="time">Reloj.</param>
public sealed class PcConnector(Func<MachineIdentity> identity, PeerStore known, string name, TimeProvider time) : IPcConnector
{
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(8);

    // El otro PC puede tardar un poco en sus cuentas, y no más: nadie escribe nada durante el acuerdo.
    private static readonly TimeSpan GreetingTimeout = TimeSpan.FromSeconds(20);

    public PeerStore Known { get; } = known;

    public Task<TrustedPeer> PairAsync(PcAddress address, string code, CancellationToken cancellation) =>
        GreetAsync(address, (pipe, me) =>
        {
            string otherName = PairingRequest.Send(pipe, me, name, code);
            var peer = new TrustedPeer(pipe.Peer.Value, otherName, address.ToString(), time.GetUtcNow());
            Known.Trust(peer);
            pipe.Dispose();
            return peer;
        }, cancellation);

    public Task<PcConnection> ConnectAsync(TrustedPeer peer, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(peer);
        if (!PcAddress.TryParse(peer.Address, out PcAddress address))
        {
            throw new LinkException(LinkProblem.Unreachable, "No se sabe la dirección del otro PC.");
        }

        return GreetAsync(address, (pipe, _) =>
        {
            if (pipe.Peer.Value != peer.Id)
            {
                throw new LinkException(LinkProblem.WrongMachine, "Responde un PC distinto del que se emparejó.");
            }

            pipe.Write(MessageType.Hello, new Hello(HelloIntent.Connect, name).Write().Span);
            Welcome welcome = Welcome.Read(pipe.Expect(MessageType.Welcome));
            return new PcConnection(new LinkSession(pipe), welcome.Name);
        }, cancellation);
    }

    private async Task<T> GreetAsync<T>(PcAddress address, Func<MessagePipe, MachineIdentity, T> greet, CancellationToken cancellation)
    {
        MachineIdentity me = identity();
        Socket socket = await OpenAsync(address, cancellation).ConfigureAwait(false);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        limit.CancelAfter(GreetingTimeout);

        // El acuerdo bloquea su hilo; cancelar es cerrar la conexión.
        using CancellationTokenRegistration stop = limit.Token.Register(socket.Dispose);
        try
        {
            return await Task.Factory.StartNew(
                () => greet(new MessagePipe(SecureChannel.Connect(socket, me)), me),
                CancellationToken.None,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default).ConfigureAwait(false);
        }
        catch (Exception)
        {
            socket.Dispose();
            cancellation.ThrowIfCancellationRequested();
            throw;
        }
    }

    private static async Task<Socket> OpenAsync(PcAddress address, CancellationToken cancellation)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        limit.CancelAfter(ConnectTimeout);
        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);
        try
        {
            await socket.ConnectAsync(address.Host, address.Port, limit.Token).ConfigureAwait(false);
            return socket;
        }
        catch (Exception error) when (error is SocketException or OperationCanceledException)
        {
            socket.Dispose();
            cancellation.ThrowIfCancellationRequested();
            throw new LinkException(LinkProblem.Unreachable, $"No responde nadie en {address}.", error);
        }
    }
}
