namespace RemoteDevices.Video.Recorder;

/// <summary>El índice de una pista de un MP4: tamaño, duración y lugar de cada paquete.</summary>
internal sealed class Mp4Track(uint timescale)
{
    private readonly List<(uint Count, uint Duration)> _durations = [];
    private readonly List<(uint FirstChunk, uint Samples)> _chunkSizes = [];
    private uint _inChunk;
    private long _chunkEnd = -1;

    /// <summary>Unidades de tiempo por segundo.</summary>
    public uint Timescale => timescale;

    public List<uint> Sizes { get; } = [];

    /// <summary>Dónde empieza cada grupo de paquetes seguidos.</summary>
    public List<long> Chunks { get; } = [];

    /// <summary>Número de cada fotograma completo, contando desde uno.</summary>
    public List<uint> KeyFrames { get; } = [];

    /// <summary>Paquetes seguidos que duran lo mismo.</summary>
    public IReadOnlyList<(uint Count, uint Duration)> Durations => _durations;

    /// <summary>Paquetes en cada grupo; solo se anota cuando cambia.</summary>
    public IReadOnlyList<(uint FirstChunk, uint Samples)> ChunkSizes
    {
        get
        {
            CloseChunk();
            return _chunkSizes;
        }
    }

    /// <summary>Lo que duran los paquetes ya cerrados.</summary>
    public long Duration { get; private set; }

    /// <summary>Anota un paquete. Su duración se sabe cuando llega el siguiente.</summary>
    public void Add(long position, int size, bool isKeyFrame)
    {
        if (position != _chunkEnd)
        {
            CloseChunk();
            Chunks.Add(position);
        }

        _inChunk++;
        _chunkEnd = position + size;
        Sizes.Add((uint)size);
        if (isKeyFrame)
        {
            KeyFrames.Add((uint)Sizes.Count);
        }
    }

    /// <summary>El último paquete anotado termina en este momento, contado desde el principio de la pista.</summary>
    public void EndLast(long time)
    {
        uint duration = (uint)Math.Clamp(time - Duration, 1, uint.MaxValue);
        Duration += duration;
        if (_durations.Count > 0 && _durations[^1].Duration == duration)
        {
            _durations[^1] = (_durations[^1].Count + 1, duration);
        }
        else
        {
            _durations.Add((1, duration));
        }
    }

    private void CloseChunk()
    {
        if (_inChunk > 0 && (_chunkSizes.Count == 0 || _chunkSizes[^1].Samples != _inChunk))
        {
            _chunkSizes.Add(((uint)Chunks.Count, _inChunk));
        }

        _inChunk = 0;
        _chunkEnd = -1;
    }
}
