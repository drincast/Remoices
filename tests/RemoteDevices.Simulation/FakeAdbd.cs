using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Text;

namespace RemoteDevices.Simulation;

/// <summary>
/// Hace de adbd, el programa de adb que corre dentro del móvil, para que el adb real se conecte con
/// "adb connect 127.0.0.1:puerto". Cada mensaje lleva 24 bytes de cabecera, y por cada bloque enviado
/// se espera un OKAY antes del siguiente.
/// </summary>
public sealed class FakeAdbd(FakePhone phone, int port = 0) : TcpServer(port)
{
    internal const uint Connect = 0x4e584e43; // CNXN
    internal const uint Auth = 0x48545541;
    internal const uint Open = 0x4e45504f;
    internal const uint Okay = 0x59414b4f;
    internal const uint Write = 0x45545257; // WRTE
    internal const uint Close = 0x45534c43; // CLSE

    private const uint ProtocolVersion = 0x01000001;
    private const int MaxPayload = 256 * 1024;
    private const uint AuthToken = 1;
    private const uint AuthPublicKey = 3;

    protected override async Task ServeAsync(NetworkStream stream, CancellationToken cancellation)
    {
        using var link = new AdbdLink(stream);
        var streams = new ConcurrentDictionary<uint, AdbdStream>();
        using var closed = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        uint nextId = 1;
        try
        {
            while (true)
            {
                (uint command, uint arg0, uint arg1, byte[] payload) = await link.ReadAsync(cancellation).ConfigureAwait(false);
                switch (command)
                {
                    case Connect when phone.State == FakePhoneState.Online:
                        await GreetAsync(link, cancellation).ConfigureAwait(false);
                        break;
                    case Connect:
                        await link.SendAsync(Auth, AuthToken, 0, new byte[20], cancellation).ConfigureAwait(false);
                        break;
                    case Auth when arg0 == AuthPublicKey:
                        // Aquí el móvil real muestra "¿Permitir depuración USB?" y espera a la persona.
                        await WaitForPermissionAsync(cancellation).ConfigureAwait(false);
                        await GreetAsync(link, cancellation).ConfigureAwait(false);
                        break;
                    case Auth:
                        await link.SendAsync(Auth, AuthToken, 0, new byte[20], cancellation).ConfigureAwait(false);
                        break;
                    case Open:
                        string service = Encoding.UTF8.GetString(payload).TrimEnd('\0');
                        if (phone.TryOpen(service, out Func<Stream, CancellationToken, Task> handler))
                        {
                            uint localId = nextId++;
                            var channel = new AdbdStream(link, localId, arg0);
                            streams[localId] = channel;
                            await link.SendAsync(Okay, localId, arg0, default, cancellation).ConfigureAwait(false);
                            _ = RunAsync(handler, channel, closed.Token);
                        }
                        else
                        {
                            await link.SendAsync(Close, 0, arg0, default, cancellation).ConfigureAwait(false);
                        }

                        break;
                    case Write when streams.TryGetValue(arg1, out AdbdStream? target):
                        _ = target.ReceiveAsync(payload, closed.Token);
                        break;
                    case Okay when streams.TryGetValue(arg1, out AdbdStream? target):
                        target.Acknowledge();
                        break;
                    case Close when streams.TryRemove(arg1, out AdbdStream? target):
                        target.CloseFromPeer();
                        break;
                }
            }
        }
        finally
        {
            await closed.CancelAsync().ConfigureAwait(false);
            foreach (AdbdStream channel in streams.Values)
            {
                channel.CloseFromPeer();
            }
        }
    }

    private static async Task RunAsync(
        Func<Stream, CancellationToken, Task> handler,
        AdbdStream channel,
        CancellationToken cancellation)
    {
        try
        {
            await handler(channel, cancellation).ConfigureAwait(false);
            await channel.CloseAsync(cancellation).ConfigureAwait(false);
        }
        catch (Exception error) when (error is IOException or OperationCanceledException or ObjectDisposedException)
        {
            // El PC cerró este canal.
        }
    }

    private async Task WaitForPermissionAsync(CancellationToken cancellation)
    {
        while (phone.State != FakePhoneState.Online)
        {
            await Task.Delay(50, cancellation).ConfigureAwait(false);
        }
    }

    private Task GreetAsync(AdbdLink link, CancellationToken cancellation)
    {
        string banner = $"device::ro.product.name=fake;ro.product.model={phone.Model};ro.product.device=fake;features=cmd";
        return link.SendAsync(Connect, ProtocolVersion, MaxPayload, Encoding.UTF8.GetBytes(banner), cancellation);
    }

    internal static int PayloadLimit => MaxPayload;
}

/// <summary>Lee y escribe mensajes completos del protocolo de adbd.</summary>
internal sealed class AdbdLink(Stream stream) : IDisposable
{
    private readonly SemaphoreSlim _writing = new(1);

    public void Dispose() => _writing.Dispose();

    public async Task<(uint Command, uint Arg0, uint Arg1, byte[] Payload)> ReadAsync(CancellationToken cancellation)
    {
        byte[] header = new byte[24];
        await stream.ReadExactlyAsync(header, cancellation).ConfigureAwait(false);
        byte[] payload = new byte[BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(12))];
        await stream.ReadExactlyAsync(payload, cancellation).ConfigureAwait(false);
        return (Field(0), Field(4), Field(8), payload);

        uint Field(int offset) => BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(offset));
    }

    public async Task SendAsync(uint command, uint arg0, uint arg1, ReadOnlyMemory<byte> payload, CancellationToken cancellation)
    {
        byte[] message = new byte[24 + payload.Length];
        uint checksum = 0;
        foreach (byte value in payload.Span)
        {
            checksum += value;
        }

        uint[] fields = [command, arg0, arg1, (uint)payload.Length, checksum, command ^ 0xffffffff];
        for (int i = 0; i < fields.Length; i++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(message.AsSpan(i * 4), fields[i]);
        }

        payload.CopyTo(message.AsMemory(24));
        await _writing.WaitAsync(cancellation).ConfigureAwait(false);
        try
        {
            await stream.WriteAsync(message, cancellation).ConfigureAwait(false);
        }
        finally
        {
            _writing.Release();
        }
    }
}
