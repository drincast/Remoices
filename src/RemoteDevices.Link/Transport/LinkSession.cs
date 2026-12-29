using RemoteDevices.Core.Diagnostics;
using RemoteDevices.Link.Identity;
using RemoteDevices.Link.Messages;

namespace RemoteDevices.Link.Transport;

/// <summary>Orden de salida cuando hay varias cosas esperando.</summary>
public enum SendPriority
{
    /// <summary>Ratón, teclado y avisos: nunca esperan detrás de la imagen.</summary>
    Control,

    /// <summary>Imagen.</summary>
    Screen,

    /// <summary>Archivos: ocupan lo que sobra.</summary>
    Bulk,
}

/// <summary>
/// Conexión abierta entre dos PC emparejados. Un hilo lee y otro escribe. Si el otro deja de responder se cierra sola, y
/// con cada saludo mide el tiempo de ida y vuelta y la diferencia entre los dos relojes.
/// </summary>
public sealed class LinkSession : IDisposable
{
    private const int MaximumWaiting = 4096;

    private static readonly TimeSpan PingEvery = TimeSpan.FromSeconds(2);

    private readonly MessagePipe _pipe;
    private readonly TimeSpan _silenceLimit;
    private readonly Queue<Outgoing>[] _waiting = [new(), new(), new()];
    private readonly Lock _gate = new();
    private readonly SemaphoreSlim _something = new(0);
    private readonly TaskCompletionSource<LinkException> _ended = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Action<Message>? _receive;
    private LinkException? _reason;
    private long _clockOffset;
    private long _roundTrip = -1;

    /// <param name="pipe">Conexión con el saludo ya terminado. Queda a cargo de esta sesión.</param>
    /// <param name="silenceLimit">Cuánto puede callar el otro antes de darlo por perdido.</param>
    public LinkSession(MessagePipe pipe, TimeSpan? silenceLimit = null)
    {
        ArgumentNullException.ThrowIfNull(pipe);
        _pipe = pipe;
        _pipe.Limit = MessagePipe.SessionLimit;
        _silenceLimit = silenceLimit ?? TimeSpan.FromSeconds(10);
    }

    /// <summary>Termina siempre con el motivo, nunca con una excepción.</summary>
    public Task<LinkException> Ended => _ended.Task;

    /// <summary>Quién está al otro lado.</summary>
    public PeerId Peer => _pipe.Peer;

    /// <summary>Tiempo de ida y vuelta de la red. Nada hasta la primera medida.</summary>
    public TimeSpan? RoundTrip => Interlocked.Read(ref _roundTrip) is var ticks and >= 0 ? new TimeSpan(ticks) : null;

    /// <summary>Lo que hay que sumar a la hora de este PC para tener la del otro.</summary>
    public TimeSpan ClockOffset => new(Interlocked.Read(ref _clockOffset));

    /// <param name="receive">Recibe cada mensaje en el hilo que lee. Si falla, la conexión se cierra.</param>
    public void Start(Action<Message> receive)
    {
        ArgumentNullException.ThrowIfNull(receive);
        _receive = receive;
        _pipe.Channel.SetTimeouts(read: _silenceLimit, write: _silenceLimit);
        new Thread(ReadAll) { IsBackground = true, Name = "Link read" }.Start();
        new Thread(WriteAll) { IsBackground = true, Name = "Link write" }.Start();
    }

    /// <summary>Pone un mensaje en la fila y sigue. Si la conexión ya terminó, se pierde sin más.</summary>
    public void Post(MessageType type, ReadOnlyMemory<byte> payload) =>
        Enqueue(new Outgoing(type, payload, default, null), SendPriority.Control);

    /// <summary>Espera a que el mensaje salga, para no acumular más de lo que la red puede llevar.</summary>
    /// <exception cref="LinkException">La conexión terminó.</exception>
    public Task SendAsync(MessageType type, ReadOnlyMemory<byte> payload, ReadOnlyMemory<byte> more, SendPriority priority)
    {
        var sent = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Enqueue(new Outgoing(type, payload, more, sent), priority);
        return sent.Task;
    }

    /// <summary>Se despide y cierra.</summary>
    public void Close(LinkProblem problem = LinkProblem.Closed)
    {
        // Lo que espera ya no importa; la despedida sale primero si el otro sigue leyendo.
        Task sent = SendAsync(MessageType.Goodbye, new PayloadWriter().Byte((byte)problem).Written, default, SendPriority.Control);
        Task.WaitAny([sent], TimeSpan.FromMilliseconds(200));
        End(new LinkException(problem, "Se cerró la conexión desde este PC."));
    }

    public void Dispose() => End(new LinkException(LinkProblem.Closed, "Se cerró la conexión desde este PC."));

    private void ReadAll()
    {
        try
        {
            while (true)
            {
                Message message = _pipe.Read();
                switch (message.Type)
                {
                    case MessageType.Ping:
                        Post(MessageType.Pong, new PayloadWriter().I64(ReadTicks(message, 1)[0]).I64(PcClock.Now.Ticks).Written);
                        break;
                    case MessageType.Pong:
                        Measure(ReadTicks(message, 2));
                        break;
                    case MessageType.Goodbye:
                        throw new LinkException(Refused.Read(message).Problem, "El otro PC cerró la conexión.");
                    default:
                        _receive!(message);
                        break;
                }
            }
        }
        catch (LinkException error)
        {
            End(error);
        }
        catch (Exception error)
        {
            // Lo que llega de fuera no puede tumbar el programa, venga como venga.
            End(new LinkException(LinkProblem.Protocol, "No se pudo atender un mensaje del otro PC.", error));
        }
    }

    private void WriteAll()
    {
        Outgoing current = default;
        try
        {
            long nextPing = 0;
            while (!_ended.Task.IsCompleted)
            {
                TimeSpan now = PcClock.Now;
                if (now.Ticks >= nextPing)
                {
                    _pipe.Write(MessageType.Ping, new PayloadWriter().I64(now.Ticks).Written.Span);
                    nextPing = (now + PingEvery).Ticks;
                }

                if (!_something.Wait(new TimeSpan(Math.Max(0, nextPing - PcClock.Now.Ticks))))
                {
                    continue;
                }

                if (TryTake(out current))
                {
                    _pipe.Write(current.Type, current.Payload.Span, current.More.Span);
                    current.Sent?.TrySetResult();
                    current = default;
                }
            }
        }
        catch (LinkException error)
        {
            End(error);
            current.Sent?.TrySetException(error);
        }

        Drain();
    }

    private void Enqueue(Outgoing item, SendPriority priority)
    {
        bool overflow;
        lock (_gate)
        {
            if (_reason is not null)
            {
                item.Sent?.TrySetException(_reason);
                return;
            }

            Queue<Outgoing> queue = _waiting[(int)priority];
            queue.Enqueue(item);
            overflow = queue.Count > MaximumWaiting;
        }

        _something.Release();
        if (overflow)
        {
            End(new LinkException(LinkProblem.Closed, "El otro PC dejó de recibir."));
        }
    }

    private bool TryTake(out Outgoing item)
    {
        lock (_gate)
        {
            foreach (Queue<Outgoing> queue in _waiting)
            {
                if (queue.TryDequeue(out item))
                {
                    return true;
                }
            }
        }

        item = default;
        return false;
    }

    private void End(LinkException reason)
    {
        lock (_gate)
        {
            if (_reason is not null)
            {
                return;
            }

            _reason = reason;
        }

        _pipe.Dispose();
        _something.Release();
        _ended.TrySetResult(reason);
        Drain();
    }

    private void Drain()
    {
        while (TryTake(out Outgoing left))
        {
            left.Sent?.TrySetException(_reason!);
        }
    }

    private static long[] ReadTicks(Message message, int count)
    {
        PayloadReader reader = message.Read();
        var values = new long[count];
        for (int index = 0; index < count; index++)
        {
            values[index] = reader.I64();
        }

        reader.End();
        return values;
    }

    private void Measure(long[] ticks)
    {
        long now = PcClock.Now.Ticks;
        long roundTrip = now - ticks[0];
        if (roundTrip < 0 || roundTrip > _silenceLimit.Ticks)
        {
            throw PayloadReader.Malformed();
        }

        // La medida más corta es la que menos esperó en el camino; las demás solo cuentan si la red cambió.
        long best = Interlocked.Read(ref _roundTrip);
        if (best < 0 || roundTrip <= best * 3 / 2)
        {
            Interlocked.Exchange(ref _clockOffset, ticks[1] - ((ticks[0] + now) / 2));
        }

        Interlocked.Exchange(ref _roundTrip, best < 0 ? roundTrip : ((best * 3) + roundTrip) / 4);
    }

    private readonly record struct Outgoing(
        MessageType Type, ReadOnlyMemory<byte> Payload, ReadOnlyMemory<byte> More, TaskCompletionSource? Sent);
}
