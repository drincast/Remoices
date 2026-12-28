using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using RemoteDevices.Scrcpy.Control;

namespace RemoteDevices.Viewer.Video;

/// <summary>
/// Muestra un <see cref="VideoSurface"/> centrado y sin deformarlo, también cuando el móvil gira, y pasa al
/// móvil lo que se haga sobre él.
/// </summary>
public sealed class VideoView : Control
{
    public static readonly StyledProperty<VideoSurface?> SurfaceProperty =
        AvaloniaProperty.Register<VideoView, VideoSurface?>(nameof(Surface));

    public static readonly StyledProperty<IPhoneControl?> PhoneProperty =
        AvaloniaProperty.Register<VideoView, IPhoneControl?>(nameof(Phone));

    public static readonly StyledProperty<ICommand?> PasteCommandProperty =
        AvaloniaProperty.Register<VideoView, ICommand?>(nameof(PasteCommand));

    static VideoView() => AffectsRender<VideoView>(SurfaceProperty);

    public VideoView()
    {
        RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.MediumQuality);
        Focusable = true;
        IsTabStop = false; // se escribe en el móvil solo después de hacer clic en él
        _ = new PointerInput(this);
        _ = new KeyboardInput(this);
    }

    public VideoSurface? Surface
    {
        get => GetValue(SurfaceProperty);
        set => SetValue(SurfaceProperty, value);
    }

    /// <summary>El móvil que se maneja. Null si solo se puede ver.</summary>
    public IPhoneControl? Phone
    {
        get => GetValue(PhoneProperty);
        set => SetValue(PhoneProperty, value);
    }

    /// <summary>Lo que hace Ctrl+V: necesita el portapapeles del PC, y aquí no se conoce.</summary>
    public ICommand? PasteCommand
    {
        get => GetValue(PasteCommandProperty);
        set => SetValue(PasteCommandProperty, value);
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
