using System.Text.Json;
using System.Text.Json.Serialization;

namespace RemoteDevices.Link.Identity;

/// <summary>Un PC en el que se confía.</summary>
/// <param name="Id">Huella de su clave.</param>
/// <param name="Name">Nombre que dio al emparejarse. Solo sirve para mostrarlo.</param>
/// <param name="Address">Dirección donde se encontró, en el lado que se conecta.</param>
/// <param name="PairedAt">Cuándo se emparejó.</param>
public sealed record TrustedPeer(string Id, string Name, string? Address, DateTimeOffset PairedAt);

/// <summary>
/// PC emparejados, en un archivo de la persona. Si el archivo está dañado no se confía en nadie y se avisa: es
/// preferible volver a emparejar que dejar entrar a quien no toca.
/// </summary>
public sealed class PeerStore
{
    private readonly Lock _gate = new();
    private readonly string _file;
    private readonly List<TrustedPeer> _peers;

    public PeerStore(string file)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(file);
        _file = file;
        _peers = Load(file, out bool damaged);
        IsDamaged = damaged;
    }

    public event EventHandler? Changed;

    /// <summary>El archivo existía pero no se pudo leer.</summary>
    public bool IsDamaged { get; }

    public IReadOnlyList<TrustedPeer> All
    {
        get
        {
            lock (_gate)
            {
                return [.. _peers];
            }
        }
    }

    public TrustedPeer? Find(PeerId id)
    {
        lock (_gate)
        {
            return id.Value.Length == 0 ? null : _peers.Find(p => p.Id == id.Value);
        }
    }

    /// <summary>Agrega un PC, o actualiza su nombre y dirección si ya estaba.</summary>
    public void Trust(TrustedPeer peer)
    {
        ArgumentNullException.ThrowIfNull(peer);
        if (!PeerId.TryParse(peer.Id, out PeerId id))
        {
            throw new ArgumentException("La huella no es válida.", nameof(peer));
        }

        Change(peers =>
        {
            peers.RemoveAll(p => p.Id == id.Value);
            peers.Add(peer with { Id = id.Value });
        });
    }

    public void Forget(PeerId id) => Change(peers => peers.RemoveAll(p => p.Id == id.Value));

    private void Change(Action<List<TrustedPeer>> change)
    {
        lock (_gate)
        {
            // Primero el disco: si no se puede guardar, tampoco cambia lo que está en uso.
            List<TrustedPeer> next = [.. _peers];
            change(next);
            PrivateFile.Write(_file, JsonSerializer.SerializeToUtf8Bytes(next, PeerJson.Default.ListTrustedPeer));
            _peers.Clear();
            _peers.AddRange(next);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static List<TrustedPeer> Load(string file, out bool damaged)
    {
        damaged = false;
        if (!File.Exists(file))
        {
            return [];
        }

        try
        {
            using FileStream stream = File.OpenRead(file);
            List<TrustedPeer?> saved = JsonSerializer.Deserialize(stream, PeerJson.Default.ListTrustedPeer!) ?? [];
            return [.. saved.OfType<TrustedPeer>().Where(p => p.Name is not null && PeerId.TryParse(p.Id, out _))];
        }
        catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException)
        {
            damaged = true;
            return [];
        }
    }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(List<TrustedPeer>))]
internal sealed partial class PeerJson : JsonSerializerContext;
