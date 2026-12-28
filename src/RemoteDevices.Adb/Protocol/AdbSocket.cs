using System.Buffers.Binary;
using System.Globalization;
using System.Net.Sockets;
using System.Text;

namespace RemoteDevices.Adb.Protocol;

/// <summary>
/// Una conexión con el servidor adb del PC. Cada petición lleva su tamaño en cuatro dígitos
/// hexadecimales, y el servidor contesta OKAY o FAIL.
/// </summary>
internal sealed class AdbSocket : IDisposable
{
    private readonly TcpClient _client;

    private AdbSocket(TcpClient client)
    {
        _client = client;
        Stream = client.GetStream();
    }

    public NetworkStream Stream { get; }

    public static async Task<AdbSocket> ConnectAsync(AdbEndpoint endpoint, CancellationToken cancellation)
    {
        var client = new TcpClient { NoDelay = true };
        try
        {
            await client.ConnectAsync(endpoint.Host, endpoint.Port, cancellation).ConfigureAwait(false);
            return new AdbSocket(client);
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    public async Task RequestAsync(string service, CancellationToken cancellation)
    {
        byte[] payload = Encoding.UTF8.GetBytes(service);
        byte[] header = Encoding.ASCII.GetBytes(payload.Length.ToString("x4", CultureInfo.InvariantCulture));
        await Stream.WriteAsync((byte[])[.. header, .. payload], cancellation).ConfigureAwait(false);
        await ExpectOkayAsync(cancellation).ConfigureAwait(false);
    }

    public async Task ExpectOkayAsync(CancellationToken cancellation)
    {
        string status = Encoding.ASCII.GetString(await ReadExactAsync(4, cancellation).ConfigureAwait(false));
        switch (status)
        {
            case "OKAY":
                return;
            case "FAIL":
                throw new AdbException(await ReadTextAsync(cancellation).ConfigureAwait(false));
            default:
                throw new AdbException($"Respuesta inesperada del servidor adb: '{status}'.");
        }
    }

    /// <summary>Lee un texto precedido por su tamaño en cuatro dígitos hexadecimales.</summary>
    public async Task<string> ReadTextAsync(CancellationToken cancellation)
    {
        byte[] header = await ReadExactAsync(4, cancellation).ConfigureAwait(false);
        if (!int.TryParse(header, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int length))
        {
            throw new AdbException("El servidor adb envió un tamaño que no es válido.");
        }

        return Encoding.UTF8.GetString(await ReadExactAsync(length, cancellation).ConfigureAwait(false));
    }

    public async Task<byte[]> ReadExactAsync(int count, CancellationToken cancellation)
    {
        byte[] buffer = new byte[count];
        try
        {
            await Stream.ReadExactlyAsync(buffer, cancellation).ConfigureAwait(false);
        }
        catch (EndOfStreamException error)
        {
            throw new AdbException("El servidor adb cerró la conexión.", error);
        }

        return buffer;
    }

    /// <summary>Envía un bloque del protocolo de archivos: cuatro letras, un número y sus datos.</summary>
    public async Task SendSyncAsync(string id, int value, ReadOnlyMemory<byte> data, CancellationToken cancellation)
    {
        byte[] header = new byte[8];
        Encoding.ASCII.GetBytes(id, header);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(4), value);
        await Stream.WriteAsync(header, cancellation).ConfigureAwait(false);
        if (!data.IsEmpty)
        {
            await Stream.WriteAsync(data, cancellation).ConfigureAwait(false);
        }
    }

    public async Task<(string Id, int Value)> ReadSyncAsync(CancellationToken cancellation)
    {
        byte[] header = await ReadExactAsync(8, cancellation).ConfigureAwait(false);
        return (Encoding.ASCII.GetString(header, 0, 4), BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(4)));
    }

    public void Dispose() => _client.Dispose();
}
