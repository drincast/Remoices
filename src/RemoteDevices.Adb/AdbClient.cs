using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using RemoteDevices.Adb.Protocol;

namespace RemoteDevices.Adb;

/// <inheritdoc cref="IAdbClient"/>
public sealed class AdbClient(AdbEndpoint endpoint) : IAdbClient
{
    private const int SyncBlockSize = 64 * 1024;
    private const int RegularFileMode = 0x81A4; // 0100644

    public AdbClient()
        : this(AdbEndpoint.Default)
    {
    }

    public async Task<int> GetServerVersionAsync(CancellationToken cancellation = default)
    {
        using AdbSocket socket = await AdbSocket.ConnectAsync(endpoint, cancellation).ConfigureAwait(false);
        await socket.RequestAsync("host:version", cancellation).ConfigureAwait(false);
        string text = await socket.ReadTextAsync(cancellation).ConfigureAwait(false);
        return int.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int version)
            ? version
            : throw new AdbException($"Versión de adb no reconocida: '{text}'.");
    }

    public async IAsyncEnumerable<IReadOnlyList<AdbDevice>> TrackDevicesAsync(
        [EnumeratorCancellation] CancellationToken cancellation = default)
    {
        using AdbSocket socket = await AdbSocket.ConnectAsync(endpoint, cancellation).ConfigureAwait(false);
        await socket.RequestAsync("host:track-devices-l", cancellation).ConfigureAwait(false);
        while (true)
        {
            string text = await socket.ReadTextAsync(cancellation).ConfigureAwait(false);
            yield return DeviceListParser.Parse(text);
        }
    }

    public async Task<Stream> ExecuteAsync(string serial, string command, CancellationToken cancellation = default)
    {
        AdbSocket socket = await OpenServiceAsync(serial, "exec:" + command, cancellation).ConfigureAwait(false);

        // El flujo es dueño de la conexión: al cerrarlo se cierra el socket.
        return socket.Stream;
    }

    public async Task<string> ExecuteTextAsync(string serial, string command, CancellationToken cancellation = default)
    {
        Stream output = await ExecuteAsync(serial, command, cancellation).ConfigureAwait(false);
        using var reader = new StreamReader(output, Encoding.UTF8);
        return await reader.ReadToEndAsync(cancellation).ConfigureAwait(false);
    }

    public async Task PushAsync(
        string serial,
        Stream content,
        string remotePath,
        CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        using AdbSocket socket = await OpenServiceAsync(serial, "sync:", cancellation).ConfigureAwait(false);
        byte[] target = Encoding.UTF8.GetBytes($"{remotePath},{RegularFileMode}");
        await socket.SendSyncAsync("SEND", target.Length, target, cancellation).ConfigureAwait(false);

        byte[] block = new byte[SyncBlockSize];
        int read;
        while ((read = await content.ReadAsync(block, cancellation).ConfigureAwait(false)) > 0)
        {
            await socket.SendSyncAsync("DATA", read, block.AsMemory(0, read), cancellation).ConfigureAwait(false);
        }

        int modified = (int)DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        await socket.SendSyncAsync("DONE", modified, default, cancellation).ConfigureAwait(false);
        (string id, int length) = await socket.ReadSyncAsync(cancellation).ConfigureAwait(false);
        if (id != "OKAY")
        {
            string reason = id == "FAIL" && length is > 0 and < SyncBlockSize
                ? Encoding.UTF8.GetString(await socket.ReadExactAsync(length, cancellation).ConfigureAwait(false))
                : id;
            throw new AdbException($"No se pudo copiar el archivo al móvil: {reason}");
        }
    }

    public async Task<int> ForwardAsync(string serial, string remote, CancellationToken cancellation = default)
    {
        using AdbSocket socket = await AdbSocket.ConnectAsync(endpoint, cancellation).ConfigureAwait(false);

        // El servidor contesta dos veces: petición recibida y resultado.
        await socket.RequestAsync($"host-serial:{serial}:forward:tcp:0;{remote}", cancellation).ConfigureAwait(false);
        await socket.ExpectOkayAsync(cancellation).ConfigureAwait(false);
        string port = await socket.ReadTextAsync(cancellation).ConfigureAwait(false);
        return int.Parse(port, CultureInfo.InvariantCulture);
    }

    public async Task RemoveForwardAsync(string serial, int localPort, CancellationToken cancellation = default)
    {
        using AdbSocket socket = await AdbSocket.ConnectAsync(endpoint, cancellation).ConfigureAwait(false);
        await socket.RequestAsync($"host-serial:{serial}:killforward:tcp:{localPort}", cancellation).ConfigureAwait(false);
        await socket.ExpectOkayAsync(cancellation).ConfigureAwait(false);
    }

    private async Task<AdbSocket> OpenServiceAsync(string serial, string service, CancellationToken cancellation)
    {
        AdbSocket socket = await AdbSocket.ConnectAsync(endpoint, cancellation).ConfigureAwait(false);
        try
        {
            await socket.RequestAsync("host:transport:" + serial, cancellation).ConfigureAwait(false);
            await socket.RequestAsync(service, cancellation).ConfigureAwait(false);
            return socket;
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
