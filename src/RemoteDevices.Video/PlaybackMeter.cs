using RemoteDevices.Core.Diagnostics;
using RemoteDevices.Core.Media;

namespace RemoteDevices.Video;

/// <summary>Resumen del video desde la lectura anterior. Los tiempos son promedios; null si no llegó nada.</summary>
/// <param name="FramesPerSecond">Imágenes dibujadas en la ventana.</param>
/// <param name="ReceivedPerSecond">Imágenes que envió el móvil. Si son más, el PC no alcanzó a dibujarlas todas.</param>
/// <param name="Decoding">Descomprimir una imagen y pasarla a colores de pantalla.</param>
/// <param name="PcDelay">Desde que el paquete llega a este PC hasta que se dibuja.</param>
/// <param name="Age">Hora de este PC al dibujar, menos hora del móvil al capturar. Son relojes distintos:
/// solo sirve después de restarle la diferencia entre los dos.</param>
public readonly record struct PlaybackStats(
    int Width,
    int Height,
    double FramesPerSecond,
    double ReceivedPerSecond,
    double MegabitsPerSecond,
    TimeSpan? Decoding,
    TimeSpan? PcDelay,
    TimeSpan? Age);

/// <summary>Lleva la cuenta de lo que pasa con cada imagen. Se usa desde varios hilos.</summary>
public sealed class PlaybackMeter
{
    // Imágenes recibidas que aún pueden dibujarse. De sobra: normalmente hay una o dos.
    private const int Remembered = 64;

    private readonly Lock _gate = new();
    private readonly (TimeSpan Time, TimeSpan Arrival)[] _arrivals = new (TimeSpan, TimeSpan)[Remembered];
    private readonly Func<TimeSpan> _clock;
    private int _next;
    private int _width;
    private int _height;
    private TimeSpan _since;
    private Totals _totals;

    public PlaybackMeter(Func<TimeSpan>? clock = null)
    {
        _clock = clock ?? (() => PcClock.Now);
        _since = _clock();
    }

    public void Received(in VideoPacket packet)
    {
        lock (_gate)
        {
            _totals.Received++;
            _totals.Bytes += packet.Data.Length;
            _arrivals[_next] = (packet.Time, _clock());
            _next = (_next + 1) % Remembered;
        }
    }

    public void Decoded(TimeSpan spent)
    {
        lock (_gate)
        {
            _totals.Decoded++;
            _totals.Decoding += spent;
        }
    }

    /// <summary>La ventana dibujó la imagen capturada en ese momento.</summary>
    public void Drawn(int width, int height, TimeSpan time)
    {
        lock (_gate)
        {
            TimeSpan now = _clock();
            (_width, _height) = (width, height);
            _totals.Drawn++;
            _totals.Age += now - time;
            foreach ((TimeSpan sent, TimeSpan arrival) in _arrivals)
            {
                if (sent == time && arrival != default)
                {
                    _totals.Matched++;
                    _totals.PcDelay += now - arrival;
                    break;
                }
            }
        }
    }

    /// <summary>Devuelve lo acumulado y empieza de nuevo.</summary>
    public PlaybackStats Take()
    {
        lock (_gate)
        {
            TimeSpan now = _clock();
            double seconds = Math.Max((now - _since).TotalSeconds, 0.001);
            Totals totals = _totals;
            _totals = default;
            _since = now;
            return new PlaybackStats(
                _width,
                _height,
                totals.Drawn / seconds,
                totals.Received / seconds,
                totals.Bytes * 8 / 1e6 / seconds,
                Average(totals.Decoding, totals.Decoded),
                Average(totals.PcDelay, totals.Matched),
                Average(totals.Age, totals.Drawn));
        }
    }

    private static TimeSpan? Average(TimeSpan total, int count) => count == 0 ? null : total / count;

    private struct Totals
    {
        public int Received;
        public int Decoded;
        public int Drawn;
        public int Matched;
        public long Bytes;
        public TimeSpan Decoding;
        public TimeSpan PcDelay;
        public TimeSpan Age;
    }
}
