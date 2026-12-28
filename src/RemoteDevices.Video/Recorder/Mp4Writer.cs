using System.Buffers.Binary;

namespace RemoteDevices.Video.Recorder;

/// <summary>
/// Escribe un MP4 con el video y el sonido tal como llegan, sin volver a comprimirlos: no pierde calidad y casi no
/// gasta. El índice va al final, así que el archivo no se puede ver hasta <see cref="Finish"/>.
/// </summary>
/// <param name="file">Archivo vacío, donde se pueda volver atrás.</param>
/// <param name="video">Configuración del video.</param>
/// <param name="size">Tamaño de la imagen.</param>
/// <param name="start">Hora del primer fotograma.</param>
internal sealed class Mp4Writer(Stream file, H264Config video, (int Width, int Height) size, TimeSpan start)
{
    private const int DataHeader = 16;
    private const uint AudioRate = 48_000;
    private const int AudioPacket = 1024; // muestras que trae cada paquete AAC
    private const int AudioTolerance = 4 * AudioPacket; // unos 85 ms

    private readonly Mp4Track _video = new(90_000);
    private readonly Mp4Track _audio = new(AudioRate);
    private byte[]? _audioConfig;
    private long _dataStart;
    private long _position;
    private long _audioStart;

    public (int Width, int Height) Size => size;

    public H264Config Video => video;

    public TimeSpan Start => start;

    /// <summary>Añade un fotograma. El primero tiene que ser completo.</summary>
    public void AddVideo(ReadOnlySpan<byte> frame, TimeSpan time, bool isKeyFrame)
    {
        if (_position == 0)
        {
            Begin();
        }

        if (_video.Sizes.Count > 0)
        {
            _video.EndLast(Ticks(time, _video));
        }

        _video.Add(Write(frame), frame.Length, isKeyFrame);
    }

    /// <summary>Añade sonido. Lo anterior al primer fotograma no cuenta.</summary>
    public void AddAudio(ReadOnlySpan<byte> packet, TimeSpan time, byte[] config)
    {
        if (time < start || _position == 0)
        {
            return;
        }

        long now = Ticks(time, _audio);
        if (_audio.Sizes.Count == 0)
        {
            (_audioConfig, _audioStart) = (config, now);
        }
        else
        {
            // Las horas del móvil tiemblan un poco. Los paquetes van seguidos, salvo que de verdad falte o sobre sonido.
            long expected = _audio.Duration + AudioPacket;
            long late = now - _audioStart - expected;
            if (late < -AudioTolerance)
            {
                return;
            }

            _audio.EndLast(late > AudioTolerance ? expected + late : expected);
        }

        _audio.Add(Write(packet), packet.Length, isKeyFrame: false);
    }

    /// <summary>Escribe el índice. Sin esto el archivo no sirve.</summary>
    /// <param name="end">Hasta cuándo se ve el último fotograma.</param>
    public void Finish(TimeSpan end)
    {
        _video.EndLast(Ticks(end, _video));
        if (_audio.Sizes.Count > 0)
        {
            _audio.EndLast(_audio.Duration + AudioPacket);
        }

        file.Write(Mp4Index.Create(_video, video, size, _audio, _audioConfig, _audioStart));
        Span<byte> length = stackalloc byte[sizeof(long)];
        BinaryPrimitives.WriteInt64BigEndian(length, _position - _dataStart);
        file.Position = _dataStart + sizeof(long);
        file.Write(length);
        file.Flush();
    }

    private long Ticks(TimeSpan time, Mp4Track track) => (long)Math.Round((time - start).TotalSeconds * track.Timescale);

    private void Begin()
    {
        byte[] type = Mp4Index.FileType();
        file.Write(type);
        _dataStart = type.Length;

        // Un tamaño de 1 dice que el de verdad va después, en 64 bits: una grabación larga pasa de 4 GB.
        Span<byte> header = stackalloc byte[DataHeader];
        header.Clear();
        header[3] = 1;
        "mdat"u8.CopyTo(header[4..]);
        file.Write(header);
        _position = _dataStart + DataHeader;
    }

    /// <returns>Dónde quedó.</returns>
    private long Write(ReadOnlySpan<byte> data)
    {
        long start = _position;
        file.Write(data);
        _position += data.Length;
        return start;
    }
}
