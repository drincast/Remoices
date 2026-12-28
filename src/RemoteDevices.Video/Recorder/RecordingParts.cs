namespace RemoteDevices.Video.Recorder;

/// <summary>
/// Reparte los paquetes entre los archivos. Un MP4 solo admite un tamaño de imagen, así que cuando el móvil gira la
/// grabación sigue en otro archivo.
/// </summary>
internal sealed class RecordingParts(string path, Func<string, long> freeSpace) : IDisposable
{
    /// <summary>Se deja libre, para que el PC siga funcionando y quepa el índice del archivo.</summary>
    internal const long ReservedSpace = 200 * 1024 * 1024;

    private const int SpaceCheckInterval = 16 * 1024 * 1024;

    // La duración se guarda en 32 bits. Una grabación más larga sigue en otro archivo.
    private static readonly TimeSpan _longest = TimeSpan.FromHours(6);

    private readonly List<string> _files = [];
    private RecordingFile? _file;
    private Mp4Writer? _writer;
    private H264Config? _config;
    private TimeSpan _lastTime;
    private long _unchecked = SpaceCheckInterval;

    public IReadOnlyList<string> Files => _files;

    public void Add(in RecordedPacket packet)
    {
        CheckSpace(packet.Data.Length);
        if (packet.AudioConfig is { } audio)
        {
            _writer?.AddAudio(packet.Data, packet.Time, audio);
        }
        else
        {
            AddVideo(packet);
        }
    }

    /// <summary>Cierra el archivo actual.</summary>
    /// <param name="end">Hasta cuándo se ve la última imagen.</param>
    public void Finish(TimeSpan end)
    {
        if (_writer is not null)
        {
            using RecordingFile file = _file!; // si algo falla, lo borra
            _writer.Finish(end > _lastTime ? end : _lastTime);
            (_file, _writer) = (null, null);
            _files.Add(file.Keep());
        }
    }

    public void Dispose() => _file?.Dispose();

    private void AddVideo(in RecordedPacket packet)
    {
        byte[] frame = H264.Split(packet.Data, out H264Config? config);
        _config = config ?? _config;
        bool fits = _writer is not null && packet.Size == _writer.Size && _config!.Matches(_writer.Video);
        if (packet.IsKeyFrame && (!fits || packet.Time - _writer!.Start > _longest))
        {
            Finish(packet.Time);
            if (_config is null)
            {
                return;
            }

            _file = new RecordingFile(path, _files.Count + 1);
            _writer = new Mp4Writer(_file.Stream, _config, packet.Size, packet.Time);
            fits = true;
        }

        if (fits && frame.Length > 0)
        {
            _writer!.AddVideo(frame, packet.Time, packet.IsKeyFrame);
            _lastTime = packet.Time;
        }
    }

    private void CheckSpace(int added)
    {
        _unchecked += added;
        if (_unchecked >= SpaceCheckInterval)
        {
            _unchecked = 0;
            if (freeSpace(Path.GetDirectoryName(path)!) < ReservedSpace)
            {
                throw new IOException("Queda muy poco espacio en el disco.");
            }
        }
    }
}
