using RemoteDevices.Adb;
using RemoteDevices.Adb.Wireless;

namespace RemoteDevices.Android.Wireless;

public interface IWirelessConnector
{
    /// <summary>Lo que los móviles de la red anuncian ahora mismo.</summary>
    Task<IReadOnlyList<WirelessService>> FindAsync(CancellationToken cancellation = default);

    /// <summary>Empareja y conecta. Devuelve falso si quedó emparejado pero no se encontró en la red.</summary>
    Task<bool> PairAsync(string address, string code, CancellationToken cancellation = default);

    /// <summary>Conecta con un móvil ya emparejado.</summary>
    Task ConnectAsync(string address, CancellationToken cancellation = default);

    Task DisconnectAsync(string serial, CancellationToken cancellation = default);
}

/// <summary>
/// Une los dos pasos que Android separa: el móvil se empareja en un puerto y se conecta en otro, que se
/// conoce por su anuncio en la red.
/// </summary>
public sealed class WirelessConnector(IAdbWireless adb, TimeSpan? searchTime = null) : IWirelessConnector
{
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(500);
    private readonly int _searches = (int)Math.Ceiling((searchTime ?? TimeSpan.FromSeconds(8)) / Pause);

    public Task<IReadOnlyList<WirelessService>> FindAsync(CancellationToken cancellation = default) =>
        adb.FindAsync(cancellation);

    public Task ConnectAsync(string address, CancellationToken cancellation = default) =>
        adb.ConnectAsync(address, cancellation);

    public Task DisconnectAsync(string serial, CancellationToken cancellation = default) =>
        adb.DisconnectAsync(serial, cancellation);

    public async Task<bool> PairAsync(string address, string code, CancellationToken cancellation = default)
    {
        string name = await adb.PairAsync(address, code, cancellation).ConfigureAwait(false);
        for (int search = 0; search < _searches; search++)
        {
            IReadOnlyList<WirelessService> services = await adb.FindAsync(cancellation).ConfigureAwait(false);
            if (services.FirstOrDefault(s => s.Kind == WirelessServiceKind.Connect && s.Name == name) is { } phone)
            {
                // Por el nombre y no por la dirección: adb conecta solo a los emparejados, y con la
                // dirección el mismo móvil saldría dos veces en la lista.
                await adb.ConnectAsync(phone.Serial, cancellation).ConfigureAwait(false);
                return true;
            }

            await Task.Delay(Pause, cancellation).ConfigureAwait(false);
        }

        return false;
    }
}
