using System.Buffers.Binary;
using System.Text;

namespace RemoteDevices.Video.Recorder;

/// <summary>Las cajas de un MP4 que describen lo grabado (ISO/IEC 14496-12, -14 y -15).</summary>
internal static class Mp4Index
{
    private const uint MovieTimescale = 1000;
    private const uint Enabled = 3; // la pista se usa y forma parte de la película
    private const uint VideoTrack = 1;
    private const uint AudioTrack = 2;

    // Matriz sin giro ni cambio de tamaño.
    private static readonly byte[] _matrix =
        [.. U32(0x10000), .. U32(0), .. U32(0), .. U32(0), .. U32(0x10000), .. U32(0), .. U32(0), .. U32(0), .. U32(0x40000000)];

    public static byte[] FileType() => Box("ftyp", "isom"u8.ToArray(), U32(0x200), "isomiso2avc1mp41"u8.ToArray());

    public static byte[] Create(
        Mp4Track video, H264Config videoConfig, (int Width, int Height) size, Mp4Track audio, byte[]? audioConfig, long audioStart)
    {
        byte[] videoTrack = Track(VideoTrack, video, 0, "vide", size, Box("vmhd", U32(1), new byte[8]), VideoFormat(videoConfig, size));
        byte[] audioTrack = audioConfig is null
            ? []
            : Track(AudioTrack, audio, audioStart, "soun", default, Box("smhd", U32(0), new byte[4]), AudioFormat(audioConfig, audio.Timescale));
        uint duration = Math.Max(InMovieTime(video.Duration, video), audioConfig is null ? 0 : InMovieTime(audioStart + audio.Duration, audio));
        byte[] header = Box(
            "mvhd", U32(0), new byte[8], U32(MovieTimescale), U32(duration), U32(0x10000), U16(0x100), new byte[10], _matrix, new byte[24], U32(AudioTrack + 1));
        return Box("moov", header, videoTrack, audioTrack);
    }

    private static byte[] Track(
        uint id, Mp4Track track, long start, string kind, (int Width, int Height) size, byte[] mediaHeader, byte[] format)
    {
        uint duration = InMovieTime(track.Duration, track);
        uint wait = InMovieTime(start, track);
        byte[] header = Box(
            "tkhd", U32(Enabled), new byte[8], U32(id), U32(0), U32(wait + duration), new byte[8], U16(0), U16(0),
            U16(kind == "soun" ? 0x100u : 0), U16(0), _matrix, U32((uint)size.Width << 16), U32((uint)size.Height << 16));

        // Si la pista empieza después que la película, primero va un hueco.
        const uint NormalSpeed = 0x10000;
        byte[] edits = wait == 0
            ? []
            : Box("edts", Box(
                "elst", U32(0), U32(2), U32(wait), U32(uint.MaxValue), U32(NormalSpeed), U32(duration), U32(0), U32(NormalSpeed)));

        const uint UndefinedLanguage = 0x55C4;
        byte[] media = Box(
            "mdia",
            Box("mdhd", U32(0), new byte[8], U32(track.Timescale), U32((uint)track.Duration), U16(UndefinedLanguage), U16(0)),
            Box("hdlr", U32(0), U32(0), Encoding.ASCII.GetBytes(kind), new byte[12], new byte[1]),
            Box("minf", mediaHeader, Box("dinf", Box("dref", U32(0), U32(1), Box("url ", U32(1)))), Samples(track, format)));
        return Box("trak", header, edits, media);
    }

    private static byte[] Samples(Mp4Track track, byte[] format)
    {
        bool isLong = track.Chunks[^1] > uint.MaxValue;
        return Box(
            "stbl",
            Box("stsd", U32(0), U32(1), format),
            Table("stts", track.Durations, d => [.. U32(d.Count), .. U32(d.Duration)]),
            track.KeyFrames.Count == 0 ? [] : Table("stss", track.KeyFrames, U32),
            Table("stsc", track.ChunkSizes, c => [.. U32(c.FirstChunk), .. U32(c.Samples), .. U32(1)]),
            Table("stsz", track.Sizes, U32, U32(0)),
            isLong ? Table("co64", track.Chunks, c => [.. U32((uint)(c >> 32)), .. U32((uint)c)]) : Table("stco", track.Chunks, c => U32((uint)c)));
    }

    private static byte[] VideoFormat(H264Config config, (int Width, int Height) size)
    {
        const uint Resolution = 72 << 16;
        return Box(
            "avc1", new byte[6], U16(1), new byte[16], U16((uint)size.Width), U16((uint)size.Height), U32(Resolution), U32(Resolution),
            U32(0), U16(1), new byte[32], U16(24), U16(0xFFFF), Box("avcC", config.ToRecord()));
    }

    private static byte[] AudioFormat(byte[] config, uint rate)
    {
        const byte Aac = 0x40;
        const byte Sound = 0x15;
        byte[] decoder = Descriptor(4, [Aac, Sound, 0, 0, 0], U32(0), U32(0), Descriptor(5, config));
        byte[] stream = Descriptor(3, U16(0), [0], decoder, Descriptor(6, [2]));
        return Box("mp4a", new byte[6], U16(1), new byte[8], U16(2), U16(16), U32(0), U32(rate << 16), Box("esds", U32(0), stream));
    }

    private static uint InMovieTime(long duration, Mp4Track track) => (uint)(duration * MovieTimescale / track.Timescale);

    private static byte[] Table<T>(string type, IReadOnlyCollection<T> rows, Func<T, byte[]> write, byte[]? before = null)
    {
        using var body = new MemoryStream();
        body.Write(before);
        body.Write(U32((uint)rows.Count));
        foreach (T row in rows)
        {
            body.Write(write(row));
        }

        return Box(type, U32(0), body.ToArray());
    }

    private static byte[] Box(string type, params ReadOnlySpan<byte[]> parts)
    {
        int size = 8;
        foreach (byte[] part in parts)
        {
            size += part.Length;
        }

        byte[] box = new byte[size];
        BinaryPrimitives.WriteInt32BigEndian(box, size);
        Encoding.ASCII.GetBytes(type, box.AsSpan(4));
        int position = 8;
        foreach (byte[] part in parts)
        {
            part.CopyTo(box, position);
            position += part.Length;
        }

        return box;
    }

    /// <summary>Las descripciones del sonido usan otro formato: un número, el tamaño y el contenido.</summary>
    private static byte[] Descriptor(byte tag, params ReadOnlySpan<byte[]> parts)
    {
        byte[] content = Box("    ", parts)[8..];
        return [tag, checked((byte)(content.Length < 128 ? content.Length : throw new InvalidDataException("El sonido trae una configuración desconocida."))), .. content];
    }

    private static byte[] U32(uint value)
    {
        byte[] bytes = new byte[sizeof(uint)];
        BinaryPrimitives.WriteUInt32BigEndian(bytes, value);
        return bytes;
    }

    private static byte[] U16(uint value) => [(byte)(value >> 8), (byte)value];
}
