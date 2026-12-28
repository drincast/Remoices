namespace RemoteDevices.Simulation;

/// <summary>
/// Video H.264 grabado, partido como lo entrega el codificador de Android: primero la configuración
/// (SPS y PPS) y luego un paquete por fotograma. Cada fotograma debe venir en un solo bloque ("slice").
/// </summary>
public sealed class Recording
{
    private const int Slice = 1;
    private const int KeySlice = 5;
    private const int SequenceSettings = 7;
    private const int PictureSettings = 8;

    private Recording(byte[] config, IReadOnlyList<RecordedFrame> frames, int width, int height)
    {
        Config = config;
        Frames = frames;
        Width = width;
        Height = height;
    }

    /// <summary>540×1200, a 60 fotogramas por segundo, con los colores de <see cref="TestPattern"/>.</summary>
    public static Recording Portrait { get; } = LoadResource("portrait.h264", 540, 1200);

    /// <summary>Lo mismo con el móvil girado: 1200×540.</summary>
    public static Recording Landscape { get; } = LoadResource("landscape.h264", 1200, 540);

    public byte[] Config { get; }

    public IReadOnlyList<RecordedFrame> Frames { get; }

    public int Width { get; }

    public int Height { get; }

    public static Recording Load(string path, int width, int height) => Parse(File.ReadAllBytes(path), width, height);

    private static Recording LoadResource(string name, int width, int height)
    {
        using Stream stream = typeof(Recording).Assembly.GetManifestResourceStream(name)
            ?? throw new FileNotFoundException(name);
        byte[] data = new byte[stream.Length];
        stream.ReadExactly(data);
        return Parse(data, width, height);
    }

    private static Recording Parse(byte[] data, int width, int height)
    {
        var config = new Dictionary<int, byte[]>();
        var frames = new List<RecordedFrame>();
        int start = NextBlock(data, 0);
        while (start < data.Length)
        {
            int end = NextBlock(data, start + 3);
            int type = data[start + 3 + (data[start + 2] == 0 ? 1 : 0)] & 0x1F;
            byte[] block = data[start..end];
            switch (type)
            {
                case SequenceSettings or PictureSettings:
                    config.TryAdd(type, block);
                    break;
                case Slice or KeySlice:
                    frames.Add(new RecordedFrame(block, type == KeySlice));
                    break;
            }

            start = end;
        }

        return new Recording([.. config[SequenceSettings], .. config[PictureSettings]], frames, width, height);
    }

    /// <summary>Busca la marca 00 00 01 que abre cada bloque, con su cero previo si lo tiene.</summary>
    private static int NextBlock(byte[] data, int from)
    {
        int found = data.AsSpan(from).IndexOf((ReadOnlySpan<byte>)[0, 0, 1]);
        if (found < 0)
        {
            return data.Length;
        }

        int start = from + found;
        return start > 0 && data[start - 1] == 0 ? start - 1 : start;
    }
}

public sealed record RecordedFrame(byte[] Data, bool IsKeyFrame);
