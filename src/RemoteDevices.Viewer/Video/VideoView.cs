using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace RemoteDevices.Viewer.Video;

/// <summary>Muestra un <see cref="VideoSurface"/> centrado y sin deformarlo, también cuando el móvil gira.</summary>
public sealed class VideoView : Control
{
    public static readonly StyledProperty<VideoSurface?> SurfaceProperty =
        AvaloniaProperty.Register<VideoView, VideoSurface?>(nameof(Surface));

    static VideoView() => AffectsRender<VideoView>(SurfaceProperty);

    public VideoView() => RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.MediumQuality);

    public VideoSurface? Surface
    {
        get => GetValue(SurfaceProperty);
        set => SetValue(SurfaceProperty, value);
    }

    /// <summary>Parte del control que ocupa la imagen.</summary>
    public Rect PictureArea
    {
        get
        {
            Size picture = Surface?.Size.ToSize(1) ?? default;
            if (picture.Width <= 0 || picture.Height <= 0)
            {
                return default;
            }

            Size fitted = picture * Math.Min(Bounds.Width / picture.Width, Bounds.Height / picture.Height);
            return new Rect(Bounds.Size).CenterRect(new Rect(fitted));
        }
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        Surface?.Draw(context, PictureArea);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SurfaceProperty)
        {
            change.GetOldValue<VideoSurface?>()?.Updated -= OnUpdated;
            change.GetNewValue<VideoSurface?>()?.Updated += OnUpdated;
        }
    }

    private void OnUpdated(object? sender, EventArgs e) => InvalidateVisual();
}
