using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Threading.Channels;

namespace RemoteDevices.Simulation;

/// <summary>
/// Hace del programa de scrcpy 5.1 dentro del móvil simulado: mismas opciones, mismo socket y mismos
/// paquetes, con un video grabado en lugar de la pantalla.
/// El video y las órdenes se comprobaron con el cliente oficial de scrcpy; el sonido, solo con esta app.
/// </summary>
public sealed class FakeScrcpyServer(FakePhone phone)
{
    private const string Version = "5.1";
    private const string JarPath = "/data/local/tmp/scrcpy-server.jar";
    private const int NameSize = 64;
    private const ulong ConfigFlag = 1UL << 62;
    private const ulong KeyFrameFlag = 1UL << 61;

    private readonly ConcurrentDictionary<string, Listener> _listening = new();
    private int _sessions;
    private int _refreshes;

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

    /// <summary>Lo que suena en el móvil. Null si no deja capturarlo, como antes de Android 11.</summary>
    public RecordedSound? Sound { get; set; } = RecordedSound.Tone;

    /// <summary>Lo que la app le hace al móvil: toques, teclas y portapapeles.</summary>
    public FakeInput Input { get; } = new();

    /// <summary>Si es verdadero, el móvil no deja que lo manejen, como un Xiaomi recién sacado de la caja.</summary>
    public bool BlocksInput { get; set; }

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
        if (_listening.TryGetValue(socket, out Listener? listener) && listener.TryTake())
        {
            handler = async (stream, cancellation) =>
            {
                var client = new Client(stream, listener.Finished);
                await listener.Clients.Writer.WriteAsync(client, cancellation).ConfigureAwait(false);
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
        bool control = options.GetValueOrDefault("control") != "false";
        string socket = "localabstract:scrcpy_" + options["scid"];
        bool sound = options.GetValueOrDefault("audio") != "false";
        var listener = new Listener(1 + (sound ? 1 : 0) + (control ? 1 : 0));
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        Task controlling = Task.CompletedTask;
        Task sounding = Task.CompletedTask;
        try
        {
            await PrintAsync(output, $"[server] INFO: Device: [{phone.Manufacturer}] {phone.Model} (Android {phone.AndroidVersion})", cancellation)
                .ConfigureAwait(false);
            await Task.Delay(StartDelay, cancellation).ConfigureAwait(false);
            _listening[socket] = listener;
            Stream video = (await listener.Clients.Reader.ReadAsync(cancellation).ConfigureAwait(false)).Stream;
            await video.WriteAsync(new byte[1], cancellation).ConfigureAwait(false); // avisa que ya hay alguien

            // El programa real no dice nada más hasta tener todas las conexiones, en este orden.
            Stream? speaker = sound ? (await listener.Clients.Reader.ReadAsync(cancellation).ConfigureAwait(false)).Stream : null;
            if (control)
            {
                Stream orders = (await listener.Clients.Reader.ReadAsync(cancellation).ConfigureAwait(false)).Stream;
                controlling = ObeyAsync(orders, output, stop);
            }

            if (speaker is not null)
            {
                sounding = SendSoundAsync(speaker, options["audio_codec"], stop.Token);
            }

            await SendVideoAsync(video, output, int.Parse(options["max_fps"], CultureInfo.InvariantCulture), stop.Token).ConfigureAwait(false);
        }
        catch (Exception error) when (error is IOException or ObjectDisposedException or OperationCanceledException && !cancellation.IsCancellationRequested)
        {
            // El PC cerró el video: el programa real también termina así.
        }
        finally
        {
            _listening.TryRemove(socket, out _);
            listener.Finished.TrySetResult();
            await stop.CancelAsync().ConfigureAwait(false);
            await controlling.ConfigureAwait(false);
            await sounding.ConfigureAwait(false);
            phone.Files.TryRemove(JarPath, out _);
            Interlocked.Decrement(ref _sessions);
        }
    }

    /// <summary>Atiende las órdenes. Si la app cierra esta conexión, el programa real termina entero.</summary>
    private async Task ObeyAsync(Stream orders, Stream output, CancellationTokenSource stop)
    {
        var copied = Channel.CreateUnbounded<string>();
        void OnCopied(string text) => copied.Writer.TryWrite(text);
        if (Options.GetValueOrDefault("clipboard_autosync") != "false")
        {
            Input.Copied += OnCopied;
        }

        Task telling = TellAsync(orders, copied.Reader, stop.Token);
        try
        {
            var reader = new ControlReader(orders);
            while (await reader.ReadAsync(stop.Token).ConfigureAwait(false) is { } order)
            {
                if (order is RefreshOrder)
                {
                    Interlocked.Increment(ref _refreshes);
                    continue;
                }

                if (BlocksInput)
                {
                    await PrintAsync(
                        output,
                        "[server] ERROR: Injecting input events requires the caller (or the source of the instrumentation, if any) to have the INJECT_EVENTS permission.",
                        stop.Token).ConfigureAwait(false);
                    continue;
                }

                foreach (string line in Input.Apply(order, Screen))
                {
                    await PrintAsync(output, line, stop.Token).ConfigureAwait(false);
                }
            }
        }
        catch (Exception error) when (error is IOException or ObjectDisposedException or OperationCanceledException)
        {
            // Se cerró la conexión, o se está apagando.
        }

        Input.Copied -= OnCopied;
        await stop.CancelAsync().ConfigureAwait(false);
        await telling.ConfigureAwait(false);
    }

    /// <summary>Cuenta a la app cada texto que se copia en el móvil.</summary>
    private static async Task TellAsync(Stream app, ChannelReader<string> copied, CancellationToken cancellation)
    {
        try
        {
            await foreach (string text in copied.ReadAllAsync(cancellation).ConfigureAwait(false))
            {
                byte[] bytes = Encoding.UTF8.GetBytes(text);
                byte[] message = new byte[5 + bytes.Length]; // el tipo, cero, es «portapapeles»
                BinaryPrimitives.WriteInt32BigEndian(message.AsSpan(1), bytes.Length);
                bytes.CopyTo(message, 5);
                await app.WriteAsync(message, cancellation).ConfigureAwait(false);
            }
        }
        catch (Exception error) when (error is IOException or ObjectDisposedException or OperationCanceledException)
        {
            // Se cerró la conexión.
        }
    }

    private async Task SendVideoAsync(Stream video, Stream output, int maxFps, CancellationToken cancellation)
    {
        byte[] greeting = new byte[NameSize];
        Encoding.UTF8.GetBytes(phone.Model, greeting);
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
            // Al empezar, en cada giro y cuando la app lo pide: el tamaño, la configuración y un fotograma completo.
            (Recording current, int refreshes) = (Screen, _refreshes);
            await video.WriteAsync(SizeHeader(current), cancellation).ConfigureAwait(false);
            await SendPacketAsync(video, ConfigFlag, current.Config, cancellation).ConfigureAwait(false);
            for (int i = 0; current == Screen && refreshes == _refreshes && !Crash.IsCancellationRequested; i = (i + 1) % current.Frames.Count)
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

    private async Task SendSoundAsync(Stream speaker, string codec, CancellationToken cancellation)
    {
        try
        {
            if (Sound is not { } sound || codec != "aac")
            {
                await speaker.WriteAsync(new byte[4], cancellation).ConfigureAwait(false); // no hay sonido; el video sigue
                return;
            }

            await speaker.WriteAsync("\0aac"u8.ToArray(), cancellation).ConfigureAwait(false);
            await SendPacketAsync(speaker, ConfigFlag, sound.Config, cancellation).ConfigureAwait(false);
            TimeSpan first = phone.Uptime;
            for (int i = 0; ; i++)
            {
                TimeSpan time = first + (i * RecordedSound.PacketDuration);
                TimeSpan wait = time + RecordedSound.PacketDuration - phone.Uptime; // un paquete sale cuando ya terminó de sonar
                if (wait > TimeSpan.Zero)
                {
                    await Task.Delay(wait, cancellation).ConfigureAwait(false);
                }

                await SendPacketAsync(speaker, (ulong)time.TotalMicroseconds, sound.Packets[i % sound.Packets.Count], cancellation)
                    .ConfigureAwait(false);
            }
        }
        catch (Exception error) when (error is IOException or ObjectDisposedException or OperationCanceledException)
        {
            // Se cerró la conexión, o se está apagando.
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

    /// <summary>Espera un número fijo de conexiones, en el orden en que llegan, y después deja de escuchar.</summary>
    private sealed class Listener(int connections)
    {
        private int _left = connections;

        public Channel<Client> Clients { get; } = Channel.CreateUnbounded<Client>();

        public TaskCompletionSource Finished { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool TryTake() => Interlocked.Decrement(ref _left) >= 0;
    }

    private sealed record Client(Stream Stream, TaskCompletionSource Finished);
}
