namespace RemoteDevices.Agent.Core.Screen;

/// <summary>
/// Decide cuándo se puede mandar otra imagen y con qué calidad, según lo que tarda el visor en mostrar las anteriores.
/// Así, con una red lenta la imagen llega algo peor en vez de llegar tarde.
/// </summary>
internal sealed class FlowControl(TimeProvider time) : IDisposable
{
    /// <summary>Calidad normal: el texto se lee sin manchas.</summary>
    public const int BestQp = 24;

    private const int WorstQp = 39;

    // Una viaja, otra se decodifica y otra ya se está preparando.
    private const int MaximumInFlight = 3;

    private static readonly TimeSpan Slow = TimeSpan.FromMilliseconds(180);
    private static readonly TimeSpan Fast = TimeSpan.FromMilliseconds(90);

    private readonly Lock _gate = new();
    private readonly Queue<(long Id, long SentAt)> _inFlight = new();
    private readonly AutoResetEvent _shown = new(false);
    private int _qp = BestQp;
    private int _quick;

    public int Qp
    {
        get
        {
            lock (_gate)
            {
                return _qp;
            }
        }
    }

    public void Sent(long id)
    {
        lock (_gate)
        {
            _inFlight.Enqueue((id, time.GetTimestamp()));
        }
    }

    /// <summary>El visor mostró una imagen.</summary>
    /// <returns>Falso si no es la que tocaba.</returns>
    public bool Shown(long id)
    {
        lock (_gate)
        {
            if (!_inFlight.TryDequeue(out (long Id, long SentAt) oldest) || oldest.Id != id)
            {
                return false;
            }

            Adapt(time.GetElapsedTime(oldest.SentAt));
        }

        _shown.Set();
        return true;
    }

    /// <summary>Espera a que haya sitio para otra imagen.</summary>
    /// <returns>Falso si se acabó el tiempo.</returns>
    public bool Wait(TimeSpan limit)
    {
        lock (_gate)
        {
            if (_inFlight.Count < MaximumInFlight)
            {
                return true;
            }
        }

        _shown.WaitOne(limit);
        lock (_gate)
        {
            return _inFlight.Count < MaximumInFlight;
        }
    }

    /// <summary>Hay calma: lo próximo puede ir con la mejor calidad.</summary>
    public void Settle()
    {
        lock (_gate)
        {
            _qp = BestQp;
        }
    }

    /// <summary>Deja de esperar, porque hay otra cosa que mirar.</summary>
    public void Wake() => _shown.Set();

    public void Dispose() => _shown.Dispose();

    private void Adapt(TimeSpan delay)
    {
        if (delay > Slow)
        {
            _qp = Math.Min(_qp + 3, WorstQp);
            _quick = 0;
        }
        else if (delay < Fast && ++_quick >= 5)
        {
            _qp = Math.Max(_qp - 1, BestQp);
            _quick = 0;
        }
    }
}
