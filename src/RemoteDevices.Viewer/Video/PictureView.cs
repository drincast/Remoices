using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace RemoteDevices.Viewer.Video;

/// <summary>Muestra un <see cref="VideoSurface"/> centrado y sin deformarlo, también cuando cambia de forma.</summary>
public abstract class PictureView : Control
{
    public static readonly StyledProperty<VideoSurface?> SurfaceProperty =
        AvaloniaProperty.Register<PictureView, VideoSurface?>(nameof(Surface));

    static PictureView() => AffectsRender<PictureView>(SurfaceProperty);

    protected PictureView()
    {
        RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.MediumQuality);
        Focusable = true;
        IsTabStop = false; // se escribe en el otro equipo solo después de hacer clic en él
    }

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
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size)); // sin fondo, Avalonia no le entrega el ratón
        Surface?.Draw(context, PictureArea);
        DrawOver(context, PictureArea);
    }

    /// <summary>Lo que va encima de la imagen.</summary>
    protected virtual void DrawOver(DrawingContext context, Rect picture)
    {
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
