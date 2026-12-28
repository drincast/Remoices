using System.Threading.Channels;
using RemoteDevices.Core.Diagnostics;
using RemoteDevices.Core.Media;

namespace RemoteDevices.Video.Recorder;

/// <summary>
/// Copia a un archivo lo que envía el móvil mientras se ve. Escribe en otro hilo, para que un disco lento no detenga
/// el video. Lo que se ve queda grabado, también las contraseñas.
/// </summary>
/// <param name="freeSpace">Bytes libres en una carpeta. Null usa los del disco.</param>
public sealed class SessionRecorder(Func<string, long>? freeSpace = null) : IPacketSink
{
    private const long MaxWaiting = 64 * 1024 * 1024; // más de medio minuto de video en la mejor calidad
    private readonly Lock _gate = new();
    private readonly Func<string, long> _freeSpace = freeSpace ?? DiskSpace.Free;
    private byte[]? _audioConfig;
    private Channel<RecordedPacket>? _packets;
    private Task<RecordingResult> _writing = Task.FromResult(new RecordingResult([], null));
    private (TimeSpan Phone, TimeSpan Pc) _lastFrame;
    private TimeSpan _end;
    private long _waiting;

    /// <summary>
    /// Empieza a grabar. El primer fotograma que se guarda es completo, así que conviene pedirle uno al móvil.
    /// </summary>
    /// <param name="path">Archivo que se crea. Nunca se reemplaza uno que ya exista.</param>
    /// <returns>Termina cuando la grabación acaba, porque se detuvo o porque falló.</returns>
    public Task<RecordingResult> Start(string path)
    {
        lock (_gate)
        {
            if (!_writing.IsCompleted)
            {
                throw new InvalidOperationException("Ya se está grabando.");
            }

            Channel<RecordedPacket> packets = Channel.CreateUnbounded<RecordedPacket>(new UnboundedChannelOptions { SingleReader = true });
            (_packets, _waiting, _lastFrame, _end) = (packets, 0, default, default);
            return _writing = Task.Run(() => WriteAsync(packets.Reader, path));
        }
    }

    /// <summary>Deja de grabar y espera a que los archivos estén listos.</summary>
    public Task<RecordingResult> StopAsync()
    {
        lock (_gate)
        {
            // Con la pantalla quieta el móvil no envía nada: la última imagen dura hasta ahora.
            _end = _lastFrame.Phone + (PcClock.Now - _lastFrame.Pc);
            _packets?.Writer.TryComplete();
            _packets = null;
            return _writing;
        }
    }

    public void Add(in VideoPacket packet)
    {
        lock (_gate)
        {
            if (_packets is not null)
            {
                _lastFrame = (packet.Time, PcClock.Now);
                Send(new RecordedPacket(packet.Data.ToArray(), packet.Time) { Size = packet.Size, IsKeyFrame = packet.IsKeyFrame });
            }
        }
    }

    public void Add(in AudioPacket packet)
    {
        lock (_gate)
        {
            if (packet.IsConfig)
            {
                _audioConfig = packet.Data.ToArray(); // llega una sola vez, casi siempre antes de empezar a grabar
            }
            else if (_packets is not null && _audioConfig is not null)
            {
                Send(new RecordedPacket(packet.Data.ToArray(), packet.Time) { AudioConfig = _audioConfig });
            }
        }
    }

    private void Send(RecordedPacket packet)
    {
        if (Interlocked.Add(ref _waiting, packet.Data.Length) > MaxWaiting)
        {
            _packets!.Writer.TryComplete(new IOException("El disco es demasiado lento para grabar."));
            _packets = null;
            return;
        }

        _packets!.Writer.TryWrite(packet);
    }

    private async Task<RecordingResult> WriteAsync(ChannelReader<RecordedPacket> packets, string path)
    {
        using var recording = new RecordingParts(path, _freeSpace);
        string? error = null;
        try
        {
            await foreach (RecordedPacket packet in packets.ReadAllAsync().ConfigureAwait(false))
            {
                Interlocked.Add(ref _waiting, -packet.Data.Length);
                recording.Add(packet);
            }
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            error = problem.Message;
        }

        lock (_gate)
        {
            if (_packets?.Reader == packets)
            {
                _packets = null; // falló sin que nadie la detuviera
            }
        }

        try
        {
            recording.Finish(_end);
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            error ??= problem.Message;
        }

        return new RecordingResult([.. recording.Files], error);
    }
}

/// <summary>Lo que quedó de una grabación.</summary>
/// <param name="Files">Archivos listos para ver, en orden. Hay más de uno si el móvil giró.</param>
/// <param name="Error">Por qué se detuvo sola, si pasó.</param>
public sealed record RecordingResult(IReadOnlyList<string> Files, string? Error);

/// <summary>Un paquete copiado, a la espera de ir al disco.</summary>
internal readonly record struct RecordedPacket(byte[] Data, TimeSpan Time)
{
    public (int Width, int Height) Size { get; init; }

    public bool IsKeyFrame { get; init; }

    /// <summary>Si no es null, el paquete es de sonido.</summary>
    public byte[]? AudioConfig { get; init; }
}
