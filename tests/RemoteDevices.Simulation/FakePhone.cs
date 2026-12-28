using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace RemoteDevices.Simulation;

public enum FakePhoneState
{
    Online,
    Unauthorized,
    Offline,
}

/// <summary>
/// Un Android simulado: responde a las mismas peticiones que atiende adbd en un móvil real.
/// Solo conoce las órdenes que usa la app. Cómo se conecta con adb lo resuelven
/// <see cref="FakeAdbServer"/> y <see cref="FakeAdbd"/>.
/// </summary>
public sealed partial class FakePhone
{
    private readonly TimeSpan _started = TimeSpan.FromHours(30);
    private readonly long _created = Stopwatch.GetTimestamp();
    private FakePhoneState _state = FakePhoneState.Online;

    public event EventHandler? StateChanged;

    public FakePhone(string serial)
    {
        Serial = serial;
        Video = new FakeScrcpyServer(this);
    }

    public string Serial { get; }

    /// <summary>El programa de scrcpy que la app copia y arranca en el móvil.</summary>
    public FakeScrcpyServer Video { get; }

    public string Manufacturer { get; init; } = "acme";

    public string Model { get; init; } = "Simulado 13";

    public string AndroidVersion { get; init; } = "13";

    public int ApiLevel { get; init; } = 33;

    /// <summary>Tiempo que lleva despierto. Es el reloj con el que marca el video.</summary>
    public TimeSpan Uptime => _started + Stopwatch.GetElapsedTime(_created);

    /// <summary>Lo que tarda en preparar la respuesta de una orden de diagnóstico.</summary>
    public TimeSpan DumpDelay { get; set; } = TimeSpan.FromMilliseconds(20);

    /// <summary>Parte del procesador que dice tener ocupada, de 0 a 1.</summary>
    public double CpuUse { get; set; } = 0.25;

    /// <summary>Lo que contesta a una captura de pantalla.</summary>
    public byte[] Screenshot { get; set; } = TestPattern.Png(1080, 2400);

    public FakePhoneState State
    {
        get => _state;
        set
        {
            _state = value;
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Archivos que se copiaron al móvil.</summary>
    public ConcurrentDictionary<string, byte[]> Files { get; } = new();

    /// <summary>Órdenes recibidas, para comprobarlas en las pruebas.</summary>
    public ConcurrentQueue<string> Commands { get; } = new();

    /// <summary>Archivo que quedó con su nombre definitivo, o app instalada.</summary>
    public event Action<string>? Received;

    /// <summary>Los APK recibidos por el instalador.</summary>
    public ConcurrentQueue<byte[]> InstalledApps { get; } = new();

    /// <summary>Lo que contesta el instalador.</summary>
    public string InstallAnswer { get; set; } = "Success";

    /// <summary>Atiende un servicio de adbd. Devuelve falso si no existe.</summary>
    public bool TryOpen(string service, out Func<Stream, CancellationToken, Task> handler)
    {
        ArgumentNullException.ThrowIfNull(service);
        int colon = service.IndexOf(':', StringComparison.Ordinal);
        string argument = service[(colon + 1)..].TrimEnd('\0');
        switch (service[..(colon + 1)])
        {
            case "exec:" or "shell:":
                Commands.Enqueue(argument);
                handler = (stream, cancellation) => RunShellAsync(argument, stream, cancellation);
                return true;
            case "sync:":
                handler = ReceiveFilesAsync;
                return true;
            default:
                return Video.TryOpen(service.TrimEnd('\0'), out handler);
        }
    }

    private async Task RunShellAsync(string commandLine, Stream output, CancellationToken cancellation)
    {
        if (MovePattern().Match(commandLine) is { Success: true } move)
        {
            string answer = Move(Unquote(move.Groups["from"].Value), Unquote(move.Groups["to"].Value));
            await output.WriteAsync(Encoding.UTF8.GetBytes(answer + "\n"), cancellation).ConfigureAwait(false);
            return;
        }

        foreach (string command in commandLine.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            await RunCommandAsync(command, output, cancellation).ConfigureAwait(false);
        }
    }

    private async Task RunCommandAsync(string command, Stream output, CancellationToken cancellation)
    {
        string[] words = command.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words is ["screencap", "-p", ..])
        {
            await output.WriteAsync(Screenshot, cancellation).ConfigureAwait(false);
            return;
        }

        if (words is [['C', 'L', 'A', 'S', 'S', 'P', 'A', 'T', 'H', '=', ..], "app_process", "/", "com.genymobile.scrcpy.Server", .. string[] arguments])
        {
            await Video.RunAsync(arguments, output, cancellation).ConfigureAwait(false);
            return;
        }

        if (words is ["cmd", "package", "install", "-r", "-S", string size])
        {
            byte[] apk = new byte[int.Parse(size, CultureInfo.InvariantCulture)];
            await output.ReadExactlyAsync(apk, cancellation).ConfigureAwait(false);
            if (InstallAnswer == "Success")
            {
                InstalledApps.Enqueue(apk);
                Received?.Invoke($"app instalada, {apk.Length} bytes");
            }

            await output.WriteAsync(Encoding.UTF8.GetBytes(InstallAnswer + "\n"), cancellation).ConfigureAwait(false);
            return;
        }

        if (words is ["rm", "-f", ..])
        {
            Files.TryRemove(Unquote(command["rm -f ".Length..]), out _);
            return;
        }

        if (words[0] == "dumpsys")
        {
            await Task.Delay(DumpDelay, cancellation).ConfigureAwait(false);
        }

        string text = words switch
        {
            ["cat", "/proc/stat"] => DescribeCpu(),
            ["dumpsys", "battery"] => "Current Battery Service state:\n  level: 80\n  temperature: 315\n  technology: Li-ion\n",
            ["dumpsys", "power"] => DescribePower(),
            ["am", "broadcast", ..] => "Broadcast completed: result=0\n",
            ["getprop", string name] => GetProperty(name) + "\n",
            _ => $"/system/bin/sh: {words[0]}: inaccessible or not found\n",
        };
        await output.WriteAsync(Encoding.UTF8.GetBytes(text), cancellation).ConfigureAwait(false);
    }

    // La orden con la que la app pone el nombre definitivo. PhoneFilesTests la prueba con un intérprete real.
    [GeneratedRegex(@"^if \[ -e (?<to>'.*') \]; then echo exists; elif mv -n (?<from>'[^']*') \k<to> && ")]
    private static partial Regex MovePattern();

    private static string Unquote(string text) => text[1..^1].Replace("'\\''", "'", StringComparison.Ordinal);

    private string Move(string from, string to)
    {
        if (Files.ContainsKey(to))
        {
            return "exists";
        }

        if (!Files.TryRemove(from, out byte[]? content))
        {
            return "failed";
        }

        Files[to] = content;
        Received?.Invoke($"archivo {to}, {content.Length} bytes");
        return "moved";
    }

    // Mismos formatos que Android 13.
    private string DescribePower()
    {
        long now = (long)Uptime.TotalMilliseconds;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"POWER MANAGER (dumpsys power)\n\nPower Manager State:\n  mWakefulness=Awake\n  mLastWakeTime={now - 60000} (60000 ms ago)\n  mLastSleepTime=0 ({now} ms ago)\n");
    }

    private string DescribeCpu()
    {
        long total = (long)(Uptime.TotalSeconds * 100 * 8); // 8 núcleos, 100 cuentas por segundo
        long busy = (long)(total * CpuUse);
        return string.Create(CultureInfo.InvariantCulture, $"cpu  {busy} 0 0 {total - busy} 0 0 0 0 0 0\nintr 12345 0\nctxt 999\n");
    }

    private string GetProperty(string name) => name switch
    {
        "ro.product.manufacturer" => Manufacturer,
        "ro.product.model" => Model,
        "ro.build.version.release" => AndroidVersion,
        "ro.build.version.sdk" => ApiLevel.ToString(CultureInfo.InvariantCulture),
        _ => string.Empty,
    };

    private async Task ReceiveFilesAsync(Stream stream, CancellationToken cancellation)
    {
        string path = string.Empty;
        var content = new MemoryStream();
        byte[] header = new byte[8];
        while (await stream.ReadAtLeastAsync(header, 8, throwOnEndOfStream: false, cancellation).ConfigureAwait(false) == 8)
        {
            string id = Encoding.ASCII.GetString(header, 0, 4);
            int value = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(4));
            switch (id)
            {
                case "STAT":
                    // La app no lo pide, pero el programa adb sí. Tres ceros: el archivo no existe.
                    await stream.ReadExactlyAsync(new byte[value], cancellation).ConfigureAwait(false);
                    await stream.WriteAsync((byte[])[.. "STAT"u8, .. new byte[12]], cancellation).ConfigureAwait(false);
                    break;
                case "SEND":
                    byte[] target = new byte[value];
                    await stream.ReadExactlyAsync(target, cancellation).ConfigureAwait(false);
                    string spec = Encoding.UTF8.GetString(target);
                    path = spec[..spec.LastIndexOf(',')];
                    content.SetLength(0);
                    break;
                case "DATA":
                    byte[] block = new byte[value];
                    await stream.ReadExactlyAsync(block, cancellation).ConfigureAwait(false);
                    content.Write(block);
                    break;
                case "DONE":
                    if (path.StartsWith("/data/local/tmp/", StringComparison.Ordinal) || path.StartsWith("/sdcard/", StringComparison.Ordinal))
                    {
                        Files[path] = content.ToArray();
                        await stream.WriteAsync("OKAY\0\0\0\0"u8.ToArray(), cancellation).ConfigureAwait(false);
                    }
                    else
                    {
                        byte[] reason = Encoding.UTF8.GetBytes($"couldn't create file: Permission denied ({path})");
                        byte[] reply = [.. "FAIL"u8, 0, 0, 0, 0, .. reason];
                        BinaryPrimitives.WriteInt32LittleEndian(reply.AsSpan(4), reason.Length);
                        await stream.WriteAsync(reply, cancellation).ConfigureAwait(false);
                    }

                    break;
                default:
                    return; // QUIT u otra orden que la app no usa
            }
        }
    }
}
