using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace RemoteDevices.Link.Tests;

/// <summary>
/// Alguien en medio de la red que ve pasar los registros de TLS y puede cambiarlos, repetirlos o tirarlos.
/// </summary>
internal sealed class MeddlingProxy : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly List<Socket> _sockets = [];

    /// <summary>Recibe cada registro del visor y devuelve lo que debe llegarle al agente.</summary>
    public Func<byte[], IEnumerable<byte[]>> FromViewer { get; set; } = record => [record];

    /// <summary>Todo lo que pasó, en los dos sentidos.</summary>
    public List<byte[]> Seen { get; } = [];

    public Task<IPEndPoint> StartAsync(IPEndPoint target)
    {
        _listener.Start();
        _ = Task.Run(async () =>
        {
            Socket viewer = await _listener.AcceptSocketAsync();
            Socket agent = await Pair.DialAsync(target);
            _sockets.AddRange([viewer, agent]);
            await Task.WhenAll(
                RelayAsync(viewer, agent, record => FromViewer(record)),
                RelayAsync(agent, viewer, record => [record]));
        });
        return Task.FromResult((IPEndPoint)_listener.LocalEndpoint);
    }

    public void Dispose()
    {
        _listener.Dispose();
        _sockets.ForEach(s => s.Dispose());
    }

    private async Task RelayAsync(Socket from, Socket to, Func<byte[], IEnumerable<byte[]>> change)
    {
        using var input = new NetworkStream(from);
        using var output = new NetworkStream(to);
        try
        {
            while (true)
            {
                byte[] header = new byte[5];
                await input.ReadExactlyAsync(header);
                byte[] record = new byte[5 + BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(3))];
                header.CopyTo(record, 0);
                await input.ReadExactlyAsync(record.AsMemory(5));
                lock (Seen)
                {
                    Seen.Add(record);
                }

                foreach (byte[] changed in change(record))
                {
                    await output.WriteAsync(changed);
                }
            }
        }
        catch (Exception error) when (error is IOException or ObjectDisposedException)
        {
            from.Dispose();
            to.Dispose();
        }
    }
}
