using System.Buffers.Binary;

namespace RemoteDevices.Scrcpy;

/// <summary>
/// Separa en paquetes lo que envía scrcpy, sea video o sonido. Cada uno lleva 12 bytes de cabecera: las marcas y la
/// hora, y después el tamaño.
/// </summary>
internal sealed class PacketReader(Stream stream, int capacity)
{
    private const int HeaderSize = 12;
    private const int MaxPacketSize = 64 * 1024 * 1024;

    private readonly byte[] _header = new byte[HeaderSize];
    private byte[] _buffer = new byte[capacity];

    public ReadOnlySpan<byte> Header => _header;

    public ulong Flags => BinaryPrimitives.ReadUInt64BigEndian(_header);

    /// <returns>Falso si el móvil cerró la conexión.</returns>
    public ValueTask<bool> TryReadHeaderAsync(CancellationToken cancellation) => TryFillAsync(_header, cancellation);

    /// <summary>Lee el contenido que anunció la cabecera.</summary>
    /// <param name="offset">Dónde dejarlo, para unirlo a lo que ya se leyó.</param>
    /// <param name="cancellation">Deja de esperar.</param>
    /// <returns>Todo lo leído desde el principio del búfer, o null si el móvil cerró la conexión.</returns>
    public async ValueTask<ReadOnlyMemory<byte>?> TryReadBodyAsync(int offset, CancellationToken cancellation)
    {
        uint size = BinaryPrimitives.ReadUInt32BigEndian(_header.AsSpan(8));
        if (size is 0 or > MaxPacketSize)
        {
            throw new InvalidDataException($"El móvil anunció un paquete de {size} bytes.");
        }

        int length = offset + (int)size;
        if (_buffer.Length < length)
        {
            Array.Resize(ref _buffer, Math.Max(length, _buffer.Length * 2));
        }

        return await TryFillAsync(_buffer.AsMemory(offset, (int)size), cancellation).ConfigureAwait(false)
            ? _buffer.AsMemory(0, length)
            : default(ReadOnlyMemory<byte>?); // «null» a secas sería una memoria vacía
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
}
