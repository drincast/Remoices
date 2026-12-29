using RemoteDevices.Link.Identity;
using RemoteDevices.Link.Messages;
using RemoteDevices.Link.Transport;

namespace RemoteDevices.Link.Pairing;

/// <summary>
/// Rato en el que un PC acepta emparejarse. Lo abre la persona, sirve para una sola pareja y se cierra solo por tiempo o
/// por intentos. Con ocho cifras y tres intentos, acertar al azar es una posibilidad entre treinta y tres millones.
/// </summary>
public sealed class PairingWindow(TimeProvider time)
{
    public const int MaximumAttempts = 3;

    public static readonly TimeSpan Duration = TimeSpan.FromMinutes(2);

    private readonly Lock _gate = new();
    private string? _code;
    private DateTimeOffset _closesAt;
    private int _attemptsLeft;
    private bool _busy;

    /// <summary>Cambió el código o los intentos que quedan.</summary>
    public event EventHandler? Changed;

    /// <summary>Lo que hay que mostrar, o nada si está cerrado.</summary>
    public PairingOffer? Current
    {
        get
        {
            lock (_gate)
            {
                return IsOpen() ? new PairingOffer(_code!, _closesAt, _attemptsLeft) : null;
            }
        }
    }

    /// <summary>Muestra un código nuevo. El anterior deja de servir.</summary>
    public void Open()
    {
        lock (_gate)
        {
            _code = PairingCode.Create();
            _closesAt = time.GetUtcNow() + Duration;
            _attemptsLeft = MaximumAttempts;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Close()
    {
        lock (_gate)
        {
            _code = null;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Se empareja con quien está al otro lado de la conexión. Al volver, los dos demostraron tener el mismo código.
    /// </summary>
    /// <param name="pipe">Conexión que pidió emparejarse.</param>
    /// <param name="me">Identidad de este PC.</param>
    /// <param name="myName">Nombre que verá el otro.</param>
    /// <param name="trust">Guarda al otro como de confianza. Si falla, el otro tampoco guarda a este.</param>
    /// <exception cref="LinkException">No se está mostrando un código, o no coincide.</exception>
    public void Accept(MessagePipe pipe, MachineIdentity me, string myName, Action<PeerId> trust)
    {
        ArgumentNullException.ThrowIfNull(pipe);
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(trust);
        using PairingAttempt attempt = TryBegin(out LinkProblem problem)
            ?? throw new LinkException(problem, "No se está emparejando.");
        ReadOnlySpan<byte> welcome = new Welcome(myName).Write().Span;
        pipe.Write(MessageType.Welcome, welcome);
        PairingExchange.AsAgent(pipe, attempt.Code, me.Id);
        trust(pipe.Peer);
        attempt.Succeeded = true;
        pipe.Write(MessageType.Welcome, welcome);
    }

    /// <summary>
    /// Empieza un intento y lo descuenta de una vez, para que cortar a la mitad no regale otro. Solo hay uno a la vez.
    /// </summary>
    internal PairingAttempt? TryBegin(out LinkProblem problem)
    {
        PairingAttempt attempt;
        lock (_gate)
        {
            problem = _busy ? LinkProblem.Busy : LinkProblem.PairingClosed;
            if (_busy || !IsOpen())
            {
                return null;
            }

            _busy = true;
            _attemptsLeft--;
            attempt = new PairingAttempt(this, _code!);
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return attempt;
    }

    private void End(PairingAttempt attempt, bool paired)
    {
        lock (_gate)
        {
            _busy = false;
            if (_code == attempt.Code && (paired || _attemptsLeft == 0))
            {
                _code = null;
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private bool IsOpen() => _code is not null && time.GetUtcNow() < _closesAt && (_attemptsLeft > 0 || _busy);

    internal sealed class PairingAttempt(PairingWindow owner, string code) : IDisposable
    {
        private bool _ended;

        public string Code { get; } = code;

        public bool Succeeded { get; set; }

        public void Dispose()
        {
            if (!_ended)
            {
                _ended = true;
                owner.End(this, Succeeded);
            }
        }
    }
}

/// <summary>Código que se está mostrando.</summary>
public sealed record PairingOffer(string Code, DateTimeOffset ClosesAt, int AttemptsLeft)
{
    // Un registro escribe todos sus campos por defecto; el código no debe acabar en ningún registro.
    public override string ToString() => $"{nameof(PairingOffer)} ({AttemptsLeft} intentos)";
}
