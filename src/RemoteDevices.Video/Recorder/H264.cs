namespace RemoteDevices.Video.Recorder;

/// <summary>
/// El móvil separa los bloques del video con la marca 00 00 01. En un MP4 cada bloque lleva delante su tamaño, y la
/// configuración (SPS y PPS) va aparte.
/// </summary>
internal static class H264
{
    private const int LengthSize = sizeof(uint);
    private const int SequenceSettings = 7;
    private const int PictureSettings = 8;
    private const int Delimiter = 9;

    /// <summary>Cambia las marcas por tamaños.</summary>
    /// <param name="data">Un paquete, con su configuración si la trae.</param>
    /// <param name="config">La configuración, o null si el paquete no la trae.</param>
    /// <returns>El fotograma, sin la configuración.</returns>
    public static byte[] Split(ReadOnlySpan<byte> data, out H264Config? config)
    {
        byte[]? sequence = null;
        byte[]? picture = null;
        using var frame = new MemoryStream(data.Length + 16);
        Span<byte> length = stackalloc byte[LengthSize];
        for (int start = NextBlock(data, 0, out _); start < data.Length;)
        {
            int next = NextBlock(data, start, out int end);
            ReadOnlySpan<byte> block = data[start..end];
            start = next;
            switch (block.IsEmpty ? Delimiter : block[0] & 0x1F)
            {
                case SequenceSettings:
                    sequence = block.ToArray();
                    break;
                case PictureSettings:
                    picture = block.ToArray();
                    break;
                case Delimiter:
                    break;
                default:
                    System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(length, block.Length);
                    frame.Write(length);
                    frame.Write(block);
                    break;
            }
        }

        config = sequence is { Length: >= 4 } && picture is not null ? new H264Config(sequence, picture) : null;
        return frame.ToArray();
    }

    /// <summary>Busca la siguiente marca.</summary>
    /// <param name="data">El paquete.</param>
    /// <param name="from">Desde dónde buscar.</param>
    /// <param name="end">Dónde termina el bloque anterior, sin los ceros que lo separan de la marca.</param>
    /// <returns>Dónde empieza el bloque que sigue a la marca.</returns>
    private static int NextBlock(ReadOnlySpan<byte> data, int from, out int end)
    {
        int found = data[from..].IndexOf((ReadOnlySpan<byte>)[0, 0, 1]);
        end = found < 0 ? data.Length : from + found;
        int next = found < 0 ? data.Length : end + 3;
        while (end > from && data[end - 1] == 0)
        {
            end--;
        }

        return next;
    }
}

/// <summary>Lo que un reproductor necesita saber antes del primer fotograma.</summary>
internal sealed record H264Config(byte[] Sequence, byte[] Picture)
{
    public bool Matches(H264Config other) =>
        Sequence.AsSpan().SequenceEqual(other.Sequence) && Picture.AsSpan().SequenceEqual(other.Picture);

    /// <summary>La configuración en el formato de MP4 (AVCDecoderConfigurationRecord).</summary>
    public byte[] ToRecord()
    {
        const byte LengthsOfFourBytes = 0xFF;
        const byte OneSequence = 0xE1;
        byte profile = Sequence[1];
        byte[] record =
        [
            1, profile, Sequence[2], Sequence[3], LengthsOfFourBytes,
            OneSequence, (byte)(Sequence.Length >> 8), (byte)Sequence.Length, .. Sequence,
            1, (byte)(Picture.Length >> 8), (byte)Picture.Length, .. Picture,
        ];

        // Los perfiles altos dicen además el color: Android siempre usa 4:2:0 de 8 bits.
        return profile is 66 or 77 or 88 ? record : [.. record, 0xFD, 0xF8, 0xF8, 0];
    }
}
