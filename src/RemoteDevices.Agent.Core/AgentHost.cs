using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Logging;
using RemoteDevices.Link;
using RemoteDevices.Link.Identity;
using RemoteDevices.Link.Messages;
using RemoteDevices.Link.Pairing;
using RemoteDevices.Link.Transport;

namespace RemoteDevices.Agent.Core;

/// <summary>Lo que necesita <see cref="AgentHost"/> para atender.</summary>
public sealed record AgentHostOptions
{
    public required string Name { get; init; }

    public required MachineIdentity Identity { get; init; }

    public required PeerStore Peers { get; init; }

    public required ConnectionHistory History { get; init; }

    public required PairingWindow Pairing { get; init; }

    public required IConnectionNotice Notice { get; init; }

    public required ILogger Log { get; init; }

    public IReadOnlyList<AgentFeatureFactory> Features { get; init; } = [];

    /// <summary>Cero pide uno libre.</summary>
    public int Port { get; init; } = LinkPort.Default;

    public TimeProvider Time { get; init; } = TimeProvider.System;
}

/// <summary>
/// Puerta de entrada del PC controlado. Solo deja pasar a un PC emparejado, de uno en uno, con el aviso en pantalla y con
/// todo cifrado. A los demás les contesta por qué no y cuelga.
/// </summary>
public sealed class AgentHost : IDisposable
{
    // Quien no se ha identificado ocupa poco y por poco tiempo, venga de una dirección o de muchas.
    private const int MaximumGreetings = 16;
    private const int MaximumGreetingsPerAddress = 4;

    private static readonly TimeSpan GreetingTimeout = TimeSpan.FromSeconds(20);

    private readonly AgentHostOptions _options;
    private readonly TcpListener _listener;
    private readonly Lock _gate = new();
    private readonly List<IPAddress> _greeting = [];
    private Visit? _active;
    private bool _stopped;

    public AgentHost(AgentHostOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options;

        // Hay equipos con IPv6 apagado.
        _listener = new TcpListener(Socket.OSSupportsIPv6 ? IPAddress.IPv6Any : IPAddress.Any, options.Port);
        if (Socket.OSSupportsIPv6)
        {
            _listener.Server.DualMode = true;
        }
    }

    /// <summary>Alguien entró o salió.</summary>
    public event EventHandler? Changed;

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    /// <summary>Nombre de quien está conectado, o nada.</summary>
    public string? ActivePeer
    {
        get
        {
            lock (_gate)
            {
                return _active?.Peer.Name;
            }
        }
    }

    /// <exception cref="SocketException">El puerto está ocupado.</exception>
    public void Start()
    {
        _listener.Start(MaximumGreetings);
        new Thread(AcceptAll) { IsBackground = true, Name = "Agent accept" }.Start();
    }

    /// <summary>Corta la conexión abierta, si hay una.</summary>
    public void Cut()
    {
        Visit? active;
        lock (_gate)
        {
            active = _active;
        }

        active?.Session?.Close();
        active?.Pipe.Dispose();
    }

    /// <summary>Deja de confiar en un PC. Si está conectado, lo corta.</summary>
    public void Revoke(PeerId id)
    {
        TrustedPeer? peer = _options.Peers.Find(id);
        if (peer is null)
        {
            return;
        }

        Visit? active;
        lock (_gate)
        {
            // Dentro del mismo cerrojo que la entrada, para que nadie se cuele entre la consulta y el borrado.
            _options.Peers.Forget(id);
            active = _active?.Id == id ? _active : null;
        }

        active?.Session?.Close(LinkProblem.NotPaired);
        active?.Pipe.Dispose();
        _options.History.Add(HistoryEvent.Revoked, peer.Name, null);
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _stopped = true;
        }

        _listener.Dispose();
        Visit? active = _active;
        Cut();
        active?.Left.Wait(TimeSpan.FromSeconds(3));
    }

    private void AcceptAll()
    {
        while (true)
        {
            Socket socket;
            try
            {
                socket = _listener.AcceptSocket();
            }
            catch (Exception error) when (error is SocketException or ObjectDisposedException or InvalidOperationException)
            {
                lock (_gate)
                {
                    if (_stopped)
                    {
                        return;
                    }
                }

                _options.Log.LogWarning(error, "No se pudo atender una conexión");
                Thread.Sleep(200);
                continue;
            }

            IPAddress address = ((IPEndPoint)socket.RemoteEndPoint!).Address is { IsIPv4MappedToIPv6: true } mapped
                ? mapped.MapToIPv4()
                : ((IPEndPoint)socket.RemoteEndPoint).Address;
            if (TryEnterGreeting(address))
            {
                new Thread(() => Serve(socket, address)) { IsBackground = true, Name = "Agent visit" }.Start();
            }
            else
            {
                socket.Dispose();
            }
        }
    }

    private void Serve(Socket socket, IPAddress address)
    {
        bool greeting = true;
        Visit? visit = null;
        try
        {
            using var deadline = new Timer(static s => ((Socket)s!).Dispose(), socket, GreetingTimeout, Timeout.InfiniteTimeSpan);
            var pipe = new MessagePipe(SecureChannel.Accept(socket, _options.Identity));
            using (pipe)
            {
                visit = Greet(pipe, address);
                deadline.Change(Timeout.Infinite, Timeout.Infinite);
                LeaveGreeting(address, ref greeting);
                if (visit is not null)
                {
                    Attend(visit);
                }
            }
        }
        catch (LinkException error)
        {
            // Basta el motivo: un curioso no debe poder llenar el registro.
            _options.Log.LogInformation("Conexión rechazada: {Problem}", error.Problem);
        }
        catch (Exception error)
        {
            _options.Log.LogError(error, "Falló la atención de una conexión");
        }
        finally
        {
            socket.Dispose();
            LeaveGreeting(address, ref greeting);
            if (visit is not null)
            {
                Leave(visit);
            }
        }
    }

    /// <summary>Decide si entra. Solo devuelve algo cuando ya tiene su sitio reservado.</summary>
    private Visit? Greet(MessagePipe pipe, IPAddress address)
    {
        Hello hello;
        try
        {
            hello = Hello.Read(pipe.Expect(MessageType.Hello));
            if (hello.Intent == HelloIntent.Pair)
            {
                Pair(pipe, hello.Name, address);
                return null;
            }
        }
        catch (LinkException error) when (error.Problem != LinkProblem.Closed)
        {
            pipe.Write(MessageType.Refused, new Refused(error.Problem).Write().Span);
            throw;
        }

        LinkProblem? problem = TryEnter(pipe, address, out Visit? visit);
        if (problem is { } reason)
        {
            _options.History.Add(HistoryEvent.Refused, hello.Name, address.ToString());
            pipe.Write(MessageType.Refused, new Refused(reason).Write().Span);
            throw new LinkException(reason, "No se dejó entrar.");
        }

        return visit;
    }

    private void Pair(MessagePipe pipe, string name, IPAddress address)
    {
        try
        {
            _options.Pairing.Accept(
                pipe,
                _options.Identity,
                _options.Name,
                id => _options.Peers.Trust(new TrustedPeer(id.Value, name, null, _options.Time.GetUtcNow())));
        }
        catch (Exception error) when (error is not LinkException { Problem: LinkProblem.PairingClosed or LinkProblem.Busy })
        {
            _options.History.Add(HistoryEvent.PairingFailed, name, address.ToString());
            throw;
        }

        _options.History.Add(HistoryEvent.Paired, name, address.ToString());
    }

    private LinkProblem? TryEnter(MessagePipe pipe, IPAddress address, out Visit? visit)
    {
        visit = null;
        PeerId id = pipe.Peer;
        for (int attempt = 0; ; attempt++)
        {
            Visit? same;
            lock (_gate)
            {
                if (_stopped)
                {
                    return LinkProblem.Closed;
                }

                if (_options.Peers.Find(id) is not { } peer)
                {
                    return LinkProblem.NotPaired;
                }

                if (_active is null)
                {
                    _active = visit = new Visit(id, peer, address.ToString(), pipe, _options.Time.GetTimestamp());
                    return null;
                }

                if (_active.Id != id || attempt > 0)
                {
                    return LinkProblem.Busy;
                }

                same = _active;
            }

            // Es el mismo PC que vuelve después de un corte de red: la conexión vieja ya no le sirve.
            same.Pipe.Dispose();
            same.Left.Wait(TimeSpan.FromSeconds(3));
        }
    }

    private void Attend(Visit visit)
    {
        if (!_options.Notice.Show(visit.Peer.Name))
        {
            visit.Pipe.Write(MessageType.Refused, new Refused(LinkProblem.NoNotice).Write().Span);
            throw new LinkException(LinkProblem.NoNotice, "No se pudo mostrar el aviso.");
        }

        // Quien está conectado ve esta pantalla: con el código a la vista podría emparejar otro PC sin permiso.
        _options.Pairing.Close();

        visit.Pipe.Write(MessageType.Welcome, new Welcome(_options.Name).Write().Span);
        _options.History.Add(HistoryEvent.Connected, visit.Peer.Name, visit.Address);
        visit.Connected = true;
        _options.Log.LogInformation("Conectado {Name}", visit.Peer.Name);
        Changed?.Invoke(this, EventArgs.Empty);

        using var session = new LinkSession(visit.Pipe);
        visit.Session = session;
        List<IAgentFeature> features = [];
        try
        {
            foreach (AgentFeatureFactory create in _options.Features)
            {
                features.Add(create(session));
            }

            session.Start(message =>
            {
                if (!features.Exists(f => f.Handle(message)))
                {
                    throw new LinkException(LinkProblem.Protocol, "Mensaje desconocido.");
                }
            });
            LinkException reason = session.Ended.GetAwaiter().GetResult();
            _options.Log.LogInformation(reason.InnerException, "Terminó la conexión: {Problem}", reason.Problem);
        }
        finally
        {
            session.Dispose();
            for (int index = features.Count - 1; index >= 0; index--)
            {
                features[index].Dispose();
            }
        }
    }

    private void Leave(Visit visit)
    {
        // El aviso se quita al final, cuando ya no queda nada en marcha.
        _options.Notice.Hide();
        if (visit.Connected)
        {
            _options.History.Add(
                HistoryEvent.Disconnected, visit.Peer.Name, visit.Address, _options.Time.GetElapsedTime(visit.Since));
        }

        lock (_gate)
        {
            _active = null;
        }

        visit.Left.Set();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private bool TryEnterGreeting(IPAddress address)
    {
        lock (_gate)
        {
            if (_greeting.Count >= MaximumGreetings || _greeting.Count(address.Equals) >= MaximumGreetingsPerAddress)
            {
                return false;
            }

            _greeting.Add(address);
            return true;
        }
    }

    private void LeaveGreeting(IPAddress address, ref bool greeting)
    {
        if (greeting)
        {
            greeting = false;
            lock (_gate)
            {
                _greeting.Remove(address);
            }
        }
    }

    /// <summary>Un PC emparejado que está dentro.</summary>
    private sealed class Visit(PeerId id, TrustedPeer peer, string address, MessagePipe pipe, long since)
    {
        public PeerId Id { get; } = id;

        public TrustedPeer Peer { get; } = peer;

        public string Address { get; } = address;

        public MessagePipe Pipe { get; } = pipe;

        public long Since { get; } = since;

        public ManualResetEventSlim Left { get; } = new();

        public LinkSession? Session { get; set; }

        public bool Connected { get; set; }
    }
}
