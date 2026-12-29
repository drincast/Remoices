using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Remoices.Video;
using Remoices.Viewer.Toolkit;
using Remoices.Viewer.Video;

namespace Remoices.Viewer;

/// <summary>Lo que Avalonia pone para que funcionen las pantallas.</summary>
public sealed class AvaloniaToolkit : IUiToolkit
{
    public void Post(Action action) => Dispatcher.UIThread.Post(action);

    public IVideoSurface CreateSurface(PlaybackMeter meter) => new VideoSurface(meter);

    public IRemoteCursor CreateCursor() => new RemoteCursor();

    public IDisposable OpenImage(byte[] png)
    {
        try
        {
            return new Bitmap(new MemoryStream(png));
        }
        catch (ArgumentException error)
        {
            throw new InvalidDataException("La imagen está dañada.", error); // así avisa Avalonia de un PNG dañado
        }
    }
}
