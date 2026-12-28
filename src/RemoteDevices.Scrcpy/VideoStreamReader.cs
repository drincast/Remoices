using System.Buffers.Binary;
using RemoteDevices.Core.Media;

namespace RemoteDevices.Scrcpy;

/// <summary>Convierte en fotogramas lo que envía scrcpy por la conexión de video.</summary>
internal sealed class VideoStreamReader(Stream stream)
{
    private readonly PacketReader _packets = new(stream, 256 * 1024);
    private (int Width, int Height) _size;

    /// <returns>Null si el móvil cerró el video.</returns>
    public async ValueTask<VideoPacket?> ReadAsync(CancellationToken cancellation)
    {
        // La configuración del video llega aparte, pero el decodificador la quiere unida al fotograma que sigue.
        int configLength = 0;
        while (await _packets.TryReadHeaderAsync(cancellation).ConfigureAwait(false))
        {
            ulong flags = _packets.Flags;
            if ((flags & PacketFlags.Size) != 0)
            {
                _size = (BinaryPrimitives.ReadInt32BigEndian(_packets.Header[4..]), BinaryPrimitives.ReadInt32BigEndian(_packets.Header[8..]));
                configLength = 0; // la configuración que llegó antes del giro ya no sirve
                continue;
            }

            if (await _packets.TryReadBodyAsync(configLength, cancellation).ConfigureAwait(false) is not { } data)
            {
                return null;
            }

            if ((flags & PacketFlags.Config) != 0)
            {
                configLength = data.Length;
                continue;
            }

            return new VideoPacket(data, PacketFlags.Time(flags), (flags & PacketFlags.KeyFrame) != 0) { Size = _size };
        }

        return null;
    }
}
