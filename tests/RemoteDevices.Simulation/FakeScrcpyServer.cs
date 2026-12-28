using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Globalization;
using System.Text;

namespace RemoteDevices.Simulation;

/// <summary>
/// Hace del programa de scrcpy 5.1 dentro del móvil simulado: mismas opciones, mismo socket y mismos
/// paquetes, con un video grabado en lugar de la pantalla. Se comprobó con el cliente oficial de scrcpy.
/// </summary>
public sealed class FakeScrcpyServer(FakePhone phone)
{
    private const string Version = "5.1";
    private const string JarPath = "/data/local/tmp/scrcpy-server.jar";
    private const int NameSize = 64;
    private const ulong ConfigFlag = 1UL << 62;
    private const ulong KeyFrameFlag = 1UL << 61;

    private readonly ConcurrentDictionary<string, TaskCompletionSource<VideoClient>> _listening = new();
    private int _sessions;

    /// <summary>Lo que muestra la pantalla. Se puede cambiar en marcha, como cuando el móvil gira.</summary>
    public Recording Screen { get; set; } = Recording.Portrait;

    /// <summary>Tiempo entre fotogramas. En cero los envía tan rápido como se lean.</summary>
    public TimeSpan FrameInterval { get; set; } = TimeSpan.FromSeconds(1 / 60.0);

    /// <summary>Lo que tarda en arrancar. En un móvil real suele ser cerca de medio segundo.</summary>
    public TimeSpan StartDelay { get; set; } = TimeSpan.FromMilliseconds(150);

    /// <summary>Lo que tarda cada imagen en comprimirse y salir. Es parte del retraso que debe medir la app.</summary>
    public TimeSpan EncodeDelay { get; set; } = TimeSpan.FromMilliseconds(15);

    /// <summary>Si tiene valor, el video falla al empezar con este error.</summary>
    public string? EncoderError { get; set; }

    /// <summary>Opciones con las que arrancó el último video.</summary>
    public IReadOnlyDictionary<string, string> Options { get; private set; } = new Dictionary<string, string>();

    /// <summary>Programas en marcha ahora mismo.</summary>
    public int Sessions => _sessions;

    /// <summary>Se corta el video, como si el codificador del móvil fallara.</summary>
    public CancellationTokenSource Crash { get; } = new();

    public void Rotate() => Screen = Screen == Recording.Portrait ? Recording.Landscape : Recording.Portrait;

    /// <summary>Atiende una conexión al socket. Devuelve falso si nadie escucha en él.</summary>
    internal bool TryOpen(string socket, out Func<Stream, CancellationToken, Task> handler)
    {
        if (_listening.TryRemove(socket, out TaskCompletionSource<VideoClient>? waiting))
        {
            handler = async (stream, cancellation) =>
            {
                var client = new VideoClient(stream);
                waiting.SetResult(client);
                await client.Finished.Task.WaitAsync(cancellation).ConfigureAwait(false);
            };
            return true;
        }

        handler = (_, _) => Task.CompletedTask;
        return false;
    }

    internal async Task RunAsync(string[] arguments, Stream output, CancellationToken cancellation)
    {
        if (!phone.Files.ContainsKey(JarPath))
        {
            await PrintAsync(output, "Aborted", cancellation).ConfigureAwait(false);
            return;
        }

        if (arguments is not [Version, ..])
        {
            string message = $"[server] ERROR: The server version ({Version}) does not match the client ({arguments.FirstOrDefault()})";
            await PrintAsync(output, message, cancellation).ConfigureAwait(false);
            return;
        }

        Dictionary<string, string> options = arguments.Skip(1).Select(a => a.Split('=', 2)).ToDictionary(p => p[0], p => p[1]);
        Options = options;
        Interlocked.Increment(ref _sessions);
        VideoClient? client = null;
        try
        {
            await PrintAsync(output, $"[server] INFO: Device: [{phone.Manufacturer}] {phone.Model} (Android {phone.AndroidVersion})", cancellation)
                .ConfigureAwait(false);
            await Task.Delay(StartDelay, cancellation).ConfigureAwait(false);
            var waiting = new TaskCompletionSource<VideoClient>(TaskCreationOptions.RunContinuationsAsynchronously);
            _listening["localabstract:scrcpy_" + options["scid"]] = waiting;
            client = await waiting.Task.WaitAsync(cancellation).ConfigureAwait(false);
            await SendVideoAsync(client.Stream, output, int.Parse(options["max_fps"], CultureInfo.InvariantCulture), cancellation).ConfigureAwait(false);
        }
        catch (Exception error) when (error is IOException or ObjectDisposedException)
        {
            // El PC cerró el video: el programa real también termina así.
        }
        finally
        {
            client?.Finished.TrySetResult();
            phone.Files.TryRemove(JarPath, out _);
            Interlocked.Decrement(ref _sessions);
        }
    }

    private async Task SendVideoAsync(Stream video, Stream output, int maxFps, CancellationToken cancellation)
    {
        byte[] greeting = new byte[1 + NameSize]; // byte de aviso y nombre del móvil
        Encoding.UTF8.GetBytes(phone.Model, greeting.AsSpan(1));
        await video.WriteAsync(greeting, cancellation).ConfigureAwait(false);
        if (EncoderError is { } problem)
        {
            await PrintAsync(output, "[server] ERROR: " + problem, cancellation).ConfigureAwait(false);
            await video.WriteAsync(new byte[] { 0, 0, 0, 1 }, cancellation).ConfigureAwait(false);
            return;
        }

        await video.WriteAsync("h264"u8.ToArray(), cancellation).ConfigureAwait(false);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        TimeSpan fastest = TimeSpan.FromSeconds(1.0 / maxFps);
        TimeSpan interval = FrameInterval == TimeSpan.Zero || FrameInterval > fastest ? FrameInterval : fastest;
        long sent = 0;
        while (!Crash.IsCancellationRequested)
        {
            // Al empezar y en cada giro: el tamaño, la configuración y un fotograma completo.
            Recording current = Screen;
            await video.WriteAsync(SizeHeader(current), cancellation).ConfigureAwait(false);
            await SendPacketAsync(video, ConfigFlag, current.Config, cancellation).ConfigureAwait(false);
            for (int i = 0; current == Screen && !Crash.IsCancellationRequested; i = (i + 1) % current.Frames.Count)
            {
                RecordedFrame frame = current.Frames[i];
                ulong time = (ulong)(phone.Uptime - EncodeDelay).TotalMicroseconds; // hora en que se capturó
                await SendPacketAsync(video, time | (frame.IsKeyFrame ? KeyFrameFlag : 0), frame.Data, cancellation)
                    .ConfigureAwait(false);
                TimeSpan wait = (++sent * interval) - clock.Elapsed;
                if (wait > TimeSpan.Zero)
                {
                    await Task.Delay(wait, cancellation).ConfigureAwait(false);
                }
            }
        }
    }

    private static byte[] SizeHeader(Recording recording)
    {
        byte[] header = new byte[12];
        header[0] = 0x80;
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), recording.Width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(8), recording.Height);
        return header;
    }

    private static ValueTask SendPacketAsync(Stream video, ulong flags, byte[] data, CancellationToken cancellation)
    {
        byte[] packet = new byte[12 + data.Length];
        BinaryPrimitives.WriteUInt64BigEndian(packet, flags);
        BinaryPrimitives.WriteInt32BigEndian(packet.AsSpan(8), data.Length);
        data.CopyTo(packet, 12);
        return video.WriteAsync(packet, cancellation);
    }

    private static ValueTask PrintAsync(Stream output, string line, CancellationToken cancellation) =>
        output.WriteAsync(Encoding.UTF8.GetBytes(line + "\n"), cancellation);

    private sealed record VideoClient(Stream Stream)
    {
        public TaskCompletionSource Finished { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
