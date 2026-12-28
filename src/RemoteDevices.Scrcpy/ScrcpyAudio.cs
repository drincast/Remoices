using System.Buffers.Binary;
using System.Net.Sockets;
using RemoteDevices.Core.Media;

namespace RemoteDevices.Scrcpy;

/// <summary>El sonido del móvil. Tiene su propia conexión, para no retrasar el video.</summary>
public sealed class ScrcpyAudio : IAudioSource, IDisposable
{
    private const uint Aac = 0x00616163; // "\0aac"
    private readonly TcpClient _connection;
    private readonly PacketReader _packets;
    private bool _started;

    internal ScrcpyAudio(TcpClient connection)
    {
        _connection = connection;
        _packets = new PacketReader(connection.GetStream(), 4096);
    }

    /// <summary>El móvil no pudo capturar su sonido. El video sigue.</summary>
    public bool IsRejected { get; private set; }

    public async ValueTask<AudioPacket?> ReadAsync(CancellationToken cancellation = default)
    {
        if (!_started)
        {
            // Antes de los paquetes viene el formato, o un número bajo si el móvil no puede.
            byte[] format = new byte[sizeof(uint)];
            int read = await _connection.GetStream().ReadAtLeastAsync(format, format.Length, throwOnEndOfStream: false, cancellation)
                .ConfigureAwait(false);
            _started = true;
            IsRejected = read == format.Length && BinaryPrimitives.ReadUInt32BigEndian(format) != Aac;
            if (IsRejected || read < format.Length)
            {
                return null;
            }
        }

        if (IsRejected
            || !await _packets.TryReadHeaderAsync(cancellation).ConfigureAwait(false)
            || await _packets.TryReadBodyAsync(0, cancellation).ConfigureAwait(false) is not { } data)
        {
            return null;
        }

        return new AudioPacket(data, PacketFlags.Time(_packets.Flags), (_packets.Flags & PacketFlags.Config) != 0);
    }

    public void Dispose() => _connection.Dispose();
}
