using System.Buffers.Binary;
using System.Text;

namespace RemoteDevices.Video.Tests.Recorder;

/// <summary>Lee un MP4 siguiendo su índice, como haría un reproductor. Es independiente del código que lo escribe.</summary>
internal sealed class Mp4File
{
    private readonly byte[] _data;

    public Mp4File(string path)
    {
        _data = File.ReadAllBytes(path);
        Range movie = Find(.., "moov");
        foreach (Range track in Boxes(movie).Where(b => b.Type == "trak").Select(b => b.Content))
        {
            string kind = Text(Start(Find(track, "mdia", "hdlr")) + 8);
            Tracks[kind] = ReadTrack(track, kind);
        }
    }

    public Dictionary<string, Track> Tracks { get; } = [];

    public Track Video => Tracks["vide"];

    public Track Audio => Tracks["soun"];

    private Track ReadTrack(Range track, string kind)
    {
        double timescale = Number(Start(Find(track, "mdia", "mdhd")) + 12);
        Range table = Find(track, "mdia", "minf", "stbl");
        (string _, Range format) = Boxes((Start(Find(table, "stsd")) + 8)..End(Find(table, "stsd"))).Single();
        int[] sizes = [.. Table(table, "stsz", 1, 4).Select(r => (int)r[0])];
        uint[] keys = Boxes(table).Any(b => b.Type == "stss") ? [.. Table(table, "stss", 1).Select(r => r[0])] : [];
        uint[][] chunkSizes = [.. Table(table, "stsc", 3)];
        uint[] chunks = [.. Table(table, "stco", 1).Select(r => r[0])];
        uint[] durations = [.. Table(table, "stts", 2).SelectMany(r => Enumerable.Repeat(r[1], (int)r[0]))];
        double start = Boxes(track).Any(b => b.Type == "edts") ? Number(Start(Find(track, "edts", "elst")) + 8) / 1000.0 : 0;
        Assert.Equal(sizes.Length, durations.Length);

        var samples = new List<Sample>();
        double time = start;
        for (int chunk = 0; chunk < chunks.Length; chunk++)
        {
            long position = chunks[chunk];
            uint count = chunkSizes.Last(c => c[0] <= chunk + 1)[1];
            for (int i = 0; i < count; i++)
            {
                int index = samples.Count;
                double duration = durations[index] / timescale;
                samples.Add(new Sample(_data[(int)position..(int)(position + sizes[index])], time, duration, keys.Contains((uint)index + 1)));
                position += sizes[index];
                time += duration;
            }
        }

        Assert.Equal(sizes.Length, samples.Count);
        int fields = Start(format);
        return kind == "vide"
            ? new Track(samples, _data[Find((fields + 78)..End(format), "avcC")], (Short(fields + 24), Short(fields + 26)))
            : new Track(samples, _data[Find((fields + 28)..End(format), "esds")], default);
    }

    private IEnumerable<uint[]> Table(Range parent, string type, int columns, int skip = 0)
    {
        int position = Start(Find(parent, type)) + 4 + skip;
        uint rows = Number(position);
        for (int row = 0; row < rows; row++)
        {
            yield return [.. Enumerable.Range(0, columns).Select(c => Number(position + 4 + (((row * columns) + c) * 4)))];
        }
    }

    private Range Find(Range parent, params string[] path) =>
        path.Aggregate(parent, (range, type) => Boxes(range).Single(b => b.Type == type).Content);

    private IEnumerable<(string Type, Range Content)> Boxes(Range parent)
    {
        int position = Start(parent);
        while (position < End(parent))
        {
            long size = Number(position);
            int header = 8;
            if (size == 1)
            {
                (size, header) = (BinaryPrimitives.ReadInt64BigEndian(_data.AsSpan(position + 8)), 16);
            }

            Assert.InRange(size, header, End(parent) - position);
            yield return (Text(position + 4), (position + header)..(int)(position + size));
            position += (int)size;
        }
    }

    private int Start(Range range) => range.Start.GetOffset(_data.Length);

    private int End(Range range) => range.End.GetOffset(_data.Length);

    private string Text(int position) => Encoding.ASCII.GetString(_data, position, 4);

    private uint Number(int position) => BinaryPrimitives.ReadUInt32BigEndian(_data.AsSpan(position));

    private int Short(int position) => BinaryPrimitives.ReadUInt16BigEndian(_data.AsSpan(position));

    internal sealed record Track(IReadOnlyList<Sample> Samples, byte[] Config, (int Width, int Height) Size)
    {
        public double End => Samples[^1].Time + Samples[^1].Duration;
    }

    internal sealed record Sample(byte[] Data, double Time, double Duration, bool IsKeyFrame);
}
