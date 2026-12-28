using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using RemoteDevices.Video;
using RemoteDevices.Viewer.Video;

namespace RemoteDevices.Viewer.Tests;

public sealed class VideoSurfaceTests : IDisposable
{
    // Un reloj que solo avanza un segundo hace que "por segundo" sea la cuenta exacta.
    private readonly PlaybackMeter _meter;
    private TimeSpan _now;
    private readonly VideoSurface _surface;

    public VideoSurfaceTests()
    {
        _meter = new PlaybackMeter(() => _now);
        _surface = new VideoSurface(_meter);
    }

    public void Dispose() => _surface.Dispose();

    [AvaloniaFact]
    public async Task A_slow_drawing_does_not_stop_the_decoder()
    {
        Show(1);
        Draw();
        using ILockedFramebuffer drawing = _surface.Front!.Lock(); // el hilo de dibujo aún la está usando

        Task decoding = Task.Run(() =>
        {
            for (int second = 2; second < 10; second++)
            {
                Show(second);
            }
        });

        await decoding.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    [AvaloniaFact]
    public void Draws_the_newest_picture_and_counts_it_once()
    {
        Show(1, 40);
        Show(2, 60);
        Draw();
        Draw();

        Assert.Equal(new PixelSize(60, 20), _surface.Front!.PixelSize);
        _now = TimeSpan.FromSeconds(1);
        Assert.Equal(1, _meter.Take().FramesPerSecond);
    }

    [AvaloniaFact]
    public void Ignores_pictures_after_it_closes()
    {
        Show(1);
        _surface.Dispose();

        Show(2);
        Draw();

        Assert.Equal(0, _meter.Take().Width);
    }

    private void Draw()
    {
        using var window = new RenderTargetBitmap(new PixelSize(10, 10));
        using DrawingContext context = window.CreateDrawingContext();
        _surface.Draw(context, new Rect(0, 0, 10, 10));
    }

    private unsafe void Show(int second, int width = 40)
    {
        const int Height = 20;
        byte* memory = (byte*)NativeMemory.AllocZeroed((nuint)(width * Height * 3));
        try
        {
            int plane = width * Height;
            var planes = new YuvPlanes(memory, memory + plane, memory + (2 * plane), width, width, width);
            _surface.Show(new YuvPicture(width, Height, planes, YuvMatrix.Bt709, true, TimeSpan.FromSeconds(second)));
        }
        finally
        {
            NativeMemory.Free(memory);
        }
    }
}
