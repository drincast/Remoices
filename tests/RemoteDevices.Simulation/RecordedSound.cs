namespace RemoteDevices.Simulation;

/// <summary>
/// Sonido AAC grabado, partido como lo entrega el codificador de Android: la configuración aparte y un paquete cada
/// 1024 muestras.
/// </summary>
public sealed class RecordedSound
{
    /// <summary>Lo que dura cada paquete.</summary>
    public static readonly TimeSpan PacketDuration = TimeSpan.FromSeconds(1024 / 48_000.0);

    private RecordedSound(byte[] config, IReadOnlyList<byte[]> packets)
    {
        Config = config;
        Packets = packets;
    }

    /// <summary>Dos segundos: 440 Hz a la izquierda y 880 Hz a la derecha.</summary>
    public static RecordedSound Tone { get; } = LoadResource("tone.aac");

    public byte[] Config { get; }

    public IReadOnlyList<byte[]> Packets { get; }

    private static RecordedSound LoadResource(string name)
    {
        using Stream stream = typeof(RecordedSound).Assembly.GetManifestResourceStream(name) ?? throw new FileNotFoundException(name);
        byte[] data = new byte[stream.Length];
        stream.ReadExactly(data);

        // En el archivo cada paquete lleva delante una cabecera ADTS de 7 bytes, que Android no envía.
        const int HeaderSize = 7;
        var packets = new List<byte[]>();
        for (int start = 0; start < data.Length;)
        {
            int size = ((data[start + 3] & 3) << 11) | (data[start + 4] << 3) | (data[start + 5] >> 5);
            packets.Add(data[(start + HeaderSize)..(start + size)]);
            start += size;
        }

        return new RecordedSound([0x11, 0x90], packets); // AAC-LC, 48 000 Hz, dos canales
    }
}
