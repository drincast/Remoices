using System.Text.Json;
using System.Text.Json.Serialization;

namespace RemoteDevices.Agent.Core;

public enum HistoryEvent
{
    Connected,
    Disconnected,
    Paired,
    PairingFailed,
    Refused,
    Revoked,
    ReceivedFiles,
    SentFiles,
}

/// <param name="At">Hora local del suceso.</param>
/// <param name="Event">Qué pasó.</param>
/// <param name="Name">Nombre que dio el otro PC. Un desconocido puede poner el que quiera.</param>
/// <param name="Address">Desde qué dirección.</param>
/// <param name="Duration">Cuánto duró, al desconectarse.</param>
public sealed record HistoryEntry(DateTimeOffset At, HistoryEvent Event, string Name, string? Address, TimeSpan? Duration = null);

/// <summary>
/// Quién se conectó a este PC y cuándo, en un archivo que se puede leer con cualquier editor: una línea por suceso.
/// De lo que se hizo durante la conexión solo apunta que pasaron archivos, sin decir cuáles.
/// </summary>
public sealed class ConnectionHistory
{
    private const int Kept = 500;

    private static readonly TimeSpan RefusalPause = TimeSpan.FromMinutes(1);

    private readonly Lock _gate = new();
    private readonly string _file;
    private readonly TimeProvider _time;
    private readonly List<HistoryEntry> _entries;
    private DateTimeOffset _lastRefusal = DateTimeOffset.MinValue;

    public ConnectionHistory(string file, TimeProvider time)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(file);
        ArgumentNullException.ThrowIfNull(time);
        _file = file;
        _time = time;
        _entries = Load(file);
    }

    public event EventHandler? Changed;

    /// <summary>De lo más nuevo a lo más viejo.</summary>
    public IReadOnlyList<HistoryEntry> Latest(int count)
    {
        lock (_gate)
        {
            return [.. _entries.AsEnumerable().Reverse().Take(count)];
        }
    }

    public void Add(HistoryEvent what, string name, string? address, TimeSpan? duration = null)
    {
        lock (_gate)
        {
            DateTimeOffset now = _time.GetLocalNow();
            if (what == HistoryEvent.Refused)
            {
                // Quien llama a la puerta sin parar no puede borrar el resto del historial a fuerza de líneas.
                if (now - _lastRefusal < RefusalPause)
                {
                    return;
                }

                _lastRefusal = now;
            }

            var entry = new HistoryEntry(now, what, name, address, duration);
            _entries.Add(entry);
            Save(entry);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Save(HistoryEntry entry)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_file))!);
            if (_entries.Count <= Kept * 2)
            {
                File.AppendAllText(_file, ToLine(entry));
                return;
            }

            _entries.RemoveRange(0, _entries.Count - Kept);
            File.WriteAllLines(_file, _entries.Select(e => ToLine(e).TrimEnd()));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // La conexión no depende de poder anotarla: el aviso en pantalla sigue siendo obligatorio.
        }
    }

    private static string ToLine(HistoryEntry entry) => JsonSerializer.Serialize(entry, HistoryJson.Default.HistoryEntry) + "\n";

    private static List<HistoryEntry> Load(string file)
    {
        try
        {
            return File.Exists(file) ? [.. File.ReadLines(file).Select(Parse).OfType<HistoryEntry>()] : [];
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static HistoryEntry? Parse(string line)
    {
        try
        {
            return JsonSerializer.Deserialize(line, HistoryJson.Default.HistoryEntry);
        }
        catch (JsonException)
        {
            // Una línea a medias por un corte de luz no vale para perder las demás.
            return null;
        }
    }
}

[JsonSourceGenerationOptions(UseStringEnumConverter = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(HistoryEntry))]
internal sealed partial class HistoryJson : JsonSerializerContext;
