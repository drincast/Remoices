using System.Runtime.InteropServices;
using FFmpeg.AutoGen;

namespace RemoteDevices.Video.Sound;

/// <summary>Convierte sonido AAC en muestras de dos canales intercalados, de -1 a 1, listas para el altavoz.</summary>
public sealed unsafe class AacDecoder : IDisposable
{
    public const int SampleRate = 48_000;
    public const int Channels = 2;

    private AVCodecContext* _context;
    private AVPacket* _packet;
    private AVFrame* _frame;
    private float[] _samples = new float[2048];

    /// <param name="config">AudioSpecificConfig: lo primero que envía el móvil.</param>
    /// <param name="libraries">Carpeta con las librerías de FFmpeg.</param>
    public AacDecoder(ReadOnlySpan<byte> config, string? libraries = null)
    {
        FFmpegLibraries.Load(libraries ?? FFmpegLibraries.DefaultFolder);
        AVCodec* implementation = ffmpeg.avcodec_find_decoder(AVCodecID.AV_CODEC_ID_AAC);
        if (implementation is null)
        {
            throw new VideoException("Esta copia de FFmpeg no incluye AAC.");
        }

        _context = ffmpeg.avcodec_alloc_context3(implementation);
        _packet = ffmpeg.av_packet_alloc();
        _frame = ffmpeg.av_frame_alloc();
        _context->thread_count = 1;
        _context->extradata = (byte*)ffmpeg.av_mallocz((ulong)(config.Length + ffmpeg.AV_INPUT_BUFFER_PADDING_SIZE));
        _context->extradata_size = config.Length;
        config.CopyTo(new Span<byte>(_context->extradata, config.Length));
        int result = ffmpeg.avcodec_open2(_context, implementation, null);
        if (result < 0)
        {
            Dispose();
            throw FFmpegError.Create("abrir el decodificador de sonido", result);
        }
    }

    /// <summary>Decodifica un paquete. Si está dañado o no trae dos canales, no devuelve nada y se puede seguir.</summary>
    /// <returns>Solo es válido hasta la próxima llamada.</returns>
    public ReadOnlySpan<float> Decode(ReadOnlySpan<byte> data)
    {
        ObjectDisposedException.ThrowIf(_context is null, this);
        int result = ffmpeg.av_new_packet(_packet, data.Length); // añade el margen que exige FFmpeg
        if (result < 0)
        {
            throw FFmpegError.Create("reservar memoria", result);
        }

        data.CopyTo(new Span<byte>(_packet->data, _packet->size));
        result = ffmpeg.avcodec_send_packet(_context, _packet);
        ffmpeg.av_packet_unref(_packet);
        if (result < 0)
        {
            return [];
        }

        int count = 0;
        while (ffmpeg.avcodec_receive_frame(_context, _frame) >= 0)
        {
            if ((AVSampleFormat)_frame->format != AVSampleFormat.AV_SAMPLE_FMT_FLTP
                || _frame->ch_layout.nb_channels != Channels
                || _frame->sample_rate != SampleRate)
            {
                continue;
            }

            int length = _frame->nb_samples;
            if (_samples.Length < count + (length * Channels))
            {
                Array.Resize(ref _samples, count + (length * Channels));
            }

            var left = new ReadOnlySpan<float>(_frame->data[0], length);
            var right = new ReadOnlySpan<float>(_frame->data[1], length);
            Span<StereoSample> target = MemoryMarshal.Cast<float, StereoSample>(_samples.AsSpan(count, length * Channels));
            for (int i = 0; i < target.Length; i++)
            {
                target[i] = new StereoSample(left[i], right[i]);
            }

            count += length * Channels;
        }

        return _samples.AsSpan(0, count);
    }

    public void Dispose()
    {
        fixed (AVCodecContext** context = &_context)
        {
            ffmpeg.avcodec_free_context(context); // también libera la configuración
        }

        fixed (AVPacket** packet = &_packet)
        {
            ffmpeg.av_packet_free(packet);
        }

        fixed (AVFrame** frame = &_frame)
        {
            ffmpeg.av_frame_free(frame);
        }
    }

    private readonly record struct StereoSample(float Left, float Right);
}
