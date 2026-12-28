using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using RemoteDevices.Core.Media;
using RemoteDevices.Simulation;
using RemoteDevices.Video;

// Mide cuánto tarda este PC en decodificar y convertir cada fotograma.
//   dotnet run -c Release --project tests/RemoteDevices.Benchmarks -- <ancho> <alto> <video.h264>
int width = int.Parse(args[0], CultureInfo.InvariantCulture);
int height = int.Parse(args[1], CultureInfo.InvariantCulture);
Recording video = Recording.Load(args[2], width, height);
var decode = new List<double>();
var convert = new List<double>();
unsafe
{
    byte* pixels = (byte*)NativeMemory.Alloc((nuint)(width * height * 4));
    using var decoder = new VideoDecoder(VideoCodec.H264);
    long bytes = 0;
    foreach ((RecordedFrame frame, int index) in video.Frames.Select((f, i) => (f, i)))
    {
        byte[] data = index == 0 ? [.. video.Config, .. frame.Data] : frame.Data;
        bytes += data.Length;
        long start = Stopwatch.GetTimestamp();
        decoder.Send(new VideoPacket(data, TimeSpan.FromSeconds(index / 60.0), frame.IsKeyFrame));
        if (!decoder.TryReceive(out YuvPicture picture))
        {
            throw new InvalidOperationException($"El fotograma {index} no salió al momento.");
        }

        long middle = Stopwatch.GetTimestamp();
        BgraConverter.Convert(picture, pixels, width * 4);
        decode.Add(Stopwatch.GetElapsedTime(start, middle).TotalMilliseconds);
        convert.Add(Stopwatch.GetElapsedTime(middle).TotalMilliseconds);
    }

    NativeMemory.Free(pixels);
    Console.WriteLine($"{width}x{height} {video.Frames.Count} fotogramas, {bytes * 8 * 60 / video.Frames.Count / 1e6:F1} Mbps a 60 fps");
}

foreach ((string name, List<double> times) in new[] { ("decodificar", decode), ("convertir", convert) })
{
    times.Sort();
    Console.WriteLine($"  {name,-12} media {times.Average():F2} ms   p50 {times[times.Count / 2]:F2}   p95 {times[times.Count * 95 / 100]:F2}   máx {times[^1]:F2}");
}
