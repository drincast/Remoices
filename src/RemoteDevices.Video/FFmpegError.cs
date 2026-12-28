using FFmpeg.AutoGen;

namespace RemoteDevices.Video;

internal static unsafe class FFmpegError
{
    public static VideoException Create(string action, int code)
    {
        const int Size = 256;
        byte* text = stackalloc byte[Size];
        ffmpeg.av_strerror(code, text, Size);
        return new VideoException($"FFmpeg no pudo {action}: {new string((sbyte*)text)}");
    }
}
