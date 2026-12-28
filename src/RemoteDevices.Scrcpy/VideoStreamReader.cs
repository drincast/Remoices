using System.Buffers.Binary;
using RemoteDevices.Core.Media;

namespace RemoteDevices.Scrcpy;

/// <summary>
/// Separa en paquetes lo que envía scrcpy. Cada uno lleva 12 bytes de cabecera. Si el primer bit
/// vale 1, no trae video: anuncia el tamaño, al empezar y cada vez que el móvil gira.
/// </summary>
internal sealed class VideoStreamReader(Stream stream)
{
    private const int HeaderSize = 12;
    private const int MaxPacketSize = 64 * 1024 * 1024;
    private const ulong SizeFlag = 1UL << 63;
    private const ulong ConfigFlag = 1UL << 62;
    private const ulong KeyFrameFlag = 1UL << 61;
    private const ulong TimeMask = KeyFrameFlag - 1;

    private readonly byte[] _header = new byte[HeaderSize];
    private byte[] _buffer = new byte[256 * 1024];

    /// <returns>Null si el móvil cerró el video.</returns>
    public async ValueTask<VideoPacket?> ReadAsync(CancellationToken cancellation)
    {
        // La configuración del video llega aparte, pero el decodificador la quiere unida al fotograma que sigue.
        int configLength = 0;
        while (await TryFillAsync(_header, cancellation).ConfigureAwait(false))
        {
            ulong flags = BinaryPrimitives.ReadUInt64BigEndian(_header);
            if ((flags & SizeFlag) != 0)
            {
                // El tamaño también viene dentro del video. Lo que llegue antes del giro ya no sirve.
                configLength = 0;
                continue;
            }

            uint size = BinaryPrimitives.ReadUInt32BigEndian(_header.AsSpan(8));
            if (size is 0 or > MaxPacketSize)
            {
                throw new InvalidDataException($"El móvil anunció un paquete de video de {size} bytes.");
            }

            int length = configLength + (int)size;
            Reserve(length);
            if (!await TryFillAsync(_buffer.AsMemory(configLength, (int)size), cancellation).ConfigureAwait(false))
            {
                return null;
            }

            if ((flags & ConfigFlag) != 0)
            {
                configLength = length;
                continue;
            }

            return new VideoPacket(
                _buffer.AsMemory(0, length),
                TimeSpan.FromMicroseconds((long)(flags & TimeMask)),
                (flags & KeyFrameFlag) != 0);
        }

        return null;
    }

    private async ValueTask<bool> TryFillAsync(Memory<byte> target, CancellationToken cancellation)
    {
        try
        {
            int read = await stream.ReadAtLeastAsync(target, target.Length, throwOnEndOfStream: false, cancellation)
                .ConfigureAwait(false);
            return read == target.Length;
        }
        catch (IOException)
        {
            return false; // cable desconectado o adb cerrado
        }
    }

    private void Reserve(int length)
    {
        if (_buffer.Length < length)
        {
            Array.Resize(ref _buffer, Math.Max(length, _buffer.Length * 2));
        }
    }
}
