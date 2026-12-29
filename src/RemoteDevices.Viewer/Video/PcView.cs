using Avalonia;
using Avalonia.Media;

namespace RemoteDevices.Viewer.Video;

/// <summary>La pantalla de otro PC, con su puntero encima.</summary>
public sealed class PcView : PictureView
{
    public static readonly StyledProperty<RemoteCursor?> RemoteCursorProperty =
        AvaloniaProperty.Register<PcView, RemoteCursor?>(nameof(RemoteCursor));

    static PcView() => AffectsRender<PcView>(RemoteCursorProperty);

    public RemoteCursor? RemoteCursor
    {
        get => GetValue(RemoteCursorProperty);
        set => SetValue(RemoteCursorProperty, value);
    }

    protected override void DrawOver(DrawingContext context, Rect picture) => RemoteCursor?.Draw(context, picture);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == RemoteCursorProperty)
        {
            change.GetOldValue<RemoteCursor?>()?.Updated -= OnCursorUpdated;
            change.GetNewValue<RemoteCursor?>()?.Updated += OnCursorUpdated;
        }
    }

    private void OnCursorUpdated(object? sender, EventArgs e) => InvalidateVisual();
}
