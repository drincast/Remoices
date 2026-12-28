namespace RemoteDevices.Video.Sound;

/// <summary>
/// Decide cuánto sonido guardar antes de oírlo. Con muy poco se corta, y con mucho se atrasa respecto a la imagen.
/// Además el reloj del móvil y el del PC nunca van exactamente igual: se compensa tocando un poco más rápido o más
/// lento, tan poco que no se nota.
/// </summary>
internal sealed class SoundQueue
{
    /// <summary>Lo normal por cable. Un paquete trae 21 ms.</summary>
    internal static readonly TimeSpan MinReserve = TimeSpan.FromMilliseconds(60);

    internal static readonly TimeSpan MaxReserve = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan _step = TimeSpan.FromMilliseconds(20);
    private static readonly TimeSpan _silence = TimeSpan.FromMilliseconds(100);
    private const double MaxCorrection = 0.01;
    private const double Smoothing = 0.02;

    private TimeSpan? _lastTime;
    private double _average = MinReserve.TotalMilliseconds;

    /// <summary>Lo que se intenta tener guardado. Crece si el sonido llega a saltos, como por Wi-Fi.</summary>
    public TimeSpan Reserve { get; private set; } = MinReserve;

    /// <summary>Qué hacer antes de añadir el siguiente paquete.</summary>
    /// <param name="queued">Lo que falta por oír.</param>
    /// <param name="time">Momento del paquete, según el móvil.</param>
    public SoundStep Next(TimeSpan queued, TimeSpan time)
    {
        bool continues = _lastTime is { } last && time - last < _silence;
        _lastTime = time;
        if (queued == TimeSpan.Zero)
        {
            // Si el móvil venía sonando, el paquete llegó tarde: conviene guardar más.
            if (continues && Reserve < MaxReserve)
            {
                Reserve += _step;
            }

            _average = Reserve.TotalMilliseconds;
            return new SoundStep(Discard: false, Silence: Reserve, Speed: 1);
        }

        if (queued > Reserve + MaxReserve)
        {
            _average = Reserve.TotalMilliseconds;
            return new SoundStep(Discard: true, Silence: Reserve, Speed: 1); // se atrasó mucho: mejor un corte
        }

        _average += (queued.TotalMilliseconds - _average) * Smoothing;
        double excess = (_average / Reserve.TotalMilliseconds) - 1;
        return new SoundStep(false, TimeSpan.Zero, 1 + Math.Clamp(excess * MaxCorrection * 2, -MaxCorrection, MaxCorrection));
    }
}

/// <param name="Discard">Tirar lo que falta por oír.</param>
/// <param name="Silence">Silencio que va antes del paquete, para volver a tener reserva.</param>
/// <param name="Speed">Velocidad a la que se toca; 1 es la normal.</param>
internal readonly record struct SoundStep(bool Discard, TimeSpan Silence, double Speed);
