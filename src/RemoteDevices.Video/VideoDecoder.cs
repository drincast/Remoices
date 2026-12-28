using FFmpeg.AutoGen;
using RemoteDevices.Core.Media;

namespace RemoteDevices.Video;

/// <summary>
/// Convierte paquetes comprimidos en imágenes. Trabaja en un solo hilo y sin guardar fotogramas,
/// porque aquí importa más el retraso que la velocidad máxima.
/// </summary>
public sealed unsafe class VideoDecoder : IDisposable
{
    private AVCodecContext* _context;
    private AVPacket* _packet;
    private AVFrame* _frame;

    /// <param name="codec">Formato del video.</param>
    /// <param name="libraries">Carpeta con las librerías de FFmpeg.</param>
    public VideoDecoder(VideoCodec codec, string? libraries = null)
    {
        FFmpegLibraries.Load(libraries ?? FFmpegLibraries.DefaultFolder);
        AVCodec* implementation = ffmpeg.avcodec_find_decoder(codec switch
        {
            VideoCodec.H264 => AVCodecID.AV_CODEC_ID_H264,
            VideoCodec.H265 => AVCodecID.AV_CODEC_ID_HEVC,
            VideoCodec.Av1 => AVCodecID.AV_CODEC_ID_AV1,
            _ => throw new ArgumentOutOfRangeException(nameof(codec)),
        });
        if (implementation is null)
        {
            throw new VideoException($"Esta copia de FFmpeg no incluye {codec}.");
        }

        _context = ffmpeg.avcodec_alloc_context3(implementation);
        _packet = ffmpeg.av_packet_alloc();
        _frame = ffmpeg.av_frame_alloc();
        _context->flags |= ffmpeg.AV_CODEC_FLAG_LOW_DELAY;
        _context->thread_count = 1;
        int result = ffmpeg.avcodec_open2(_context, implementation, null);
        if (result < 0)
        {
            Dispose();
            throw Failure("abrir el decodificador", result);
        }
    }

    /// <summary>Entrega un paquete. Después hay que pedir imágenes hasta que no queden.</summary>
    /// <returns>Falso si el paquete estaba dañado; se puede seguir con el siguiente.</returns>
    public bool Send(in VideoPacket packet)
    {
        ObjectDisposedException.ThrowIf(_context is null, this);
        int result = ffmpeg.av_new_packet(_packet, packet.Data.Length); // añade el margen que exige FFmpeg
        if (result < 0)
        {
            throw Failure("reservar memoria", result);
        }

        packet.Data.Span.CopyTo(new Span<byte>(_packet->data, _packet->size));
        _packet->pts = (long)packet.Time.TotalMicroseconds;
        result = ffmpeg.avcodec_send_packet(_context, _packet);
        ffmpeg.av_packet_unref(_packet);
        return result switch
        {
            >= 0 => true,
            _ when result == ffmpeg.AVERROR_INVALIDDATA => false,
            _ => throw Failure("decodificar", result),
        };
    }

    /// <summary>Pide la siguiente imagen. Solo es válida hasta la próxima llamada a este objeto.</summary>
    public bool TryReceive(out YuvPicture picture)
    {
        ObjectDisposedException.ThrowIf(_context is null, this);
        picture = default;
        int result = ffmpeg.avcodec_receive_frame(_context, _frame);
        if (result == ffmpeg.AVERROR(ffmpeg.EAGAIN) || result == ffmpeg.AVERROR_EOF || result == ffmpeg.AVERROR_INVALIDDATA)
        {
            return false;
        }

        if (result < 0)
        {
            throw Failure("decodificar", result);
        }

        var format = (AVPixelFormat)_frame->format;
        if (format is not (AVPixelFormat.AV_PIX_FMT_YUV420P or AVPixelFormat.AV_PIX_FMT_YUVJ420P))
        {
            throw new VideoException($"El video usa un formato de color que la app no conoce: {format}.");
        }

        picture = new YuvPicture(
            _frame->width,
            _frame->height,
            new YuvPlanes(
                _frame->data[0], _frame->data[1], _frame->data[2], _frame->linesize[0], _frame->linesize[1], _frame->linesize[2]),
            Matrix(_frame->colorspace),
            FullRange: _frame->color_range == AVColorRange.AVCOL_RANGE_JPEG,
            TimeSpan.FromMicroseconds(_frame->pts));
        return true;
    }

    public void Dispose()
    {
        fixed (AVCodecContext** context = &_context)
        {
            ffmpeg.avcodec_free_context(context);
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

    // Si el móvil no lo indica, se supone BT.709, igual que hace scrcpy.
    private static YuvMatrix Matrix(AVColorSpace space) =>
        space is AVColorSpace.AVCOL_SPC_BT470BG or AVColorSpace.AVCOL_SPC_SMPTE170M ? YuvMatrix.Bt601 : YuvMatrix.Bt709;

    private static VideoException Failure(string action, int code)
    {
        const int Size = 256;
        byte* text = stackalloc byte[Size];
        ffmpeg.av_strerror(code, text, Size);
        return new VideoException($"FFmpeg no pudo {action}: {new string((sbyte*)text)}");
    }
}
