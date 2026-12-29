using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using RemoteDevices.Pc;

namespace RemoteDevices.Viewer.Video;

/// <summary>La pantalla de otro PC, con su puntero encima. Le pasa el ratón y el teclado si se puede manejar.</summary>
public sealed class PcView : PictureView
{
    public static readonly StyledProperty<RemoteCursor?> RemoteCursorProperty =
        AvaloniaProperty.Register<PcView, RemoteCursor?>(nameof(RemoteCursor));

    public static readonly StyledProperty<PcInput?> InputProperty =
        AvaloniaProperty.Register<PcView, PcInput?>(nameof(Input));

    static PcView() => AffectsRender<PcView>(RemoteCursorProperty, InputProperty, IsPointerOverProperty);

    public PcView()
    {
        _ = new PcPointerInput(this);
        _ = new PcKeyboardInput(this);
    }

    public RemoteCursor? RemoteCursor
    {
        get => GetValue(RemoteCursorProperty);
        set => SetValue(RemoteCursorProperty, value);
    }

    /// <summary>El ratón y el teclado del otro PC. Null si solo se quiere ver.</summary>
    public PcInput? Input
    {
        get => GetValue(InputProperty);
        set => SetValue(InputProperty, value);
    }

    /// <summary>El puntero de este PC hace de puntero del otro.</summary>
    private bool PointsHere => Input is not null && RemoteCursor?.Local is not null;

    protected override void DrawOver(DrawingContext context, Rect picture)
    {
        // Con el ratón encima ya se ve el de este PC, y dos punteros confunden.
        if (!PointsHere || !IsPointerOver)
        {
            RemoteCursor?.Draw(context, picture);
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == RemoteCursorProperty)
        {
            change.GetOldValue<RemoteCursor?>()?.Updated -= OnCursorUpdated;
            change.GetNewValue<RemoteCursor?>()?.Updated += OnCursorUpdated;
            ChooseCursor();
        }
        else if (change.Property == InputProperty)
        {
            ChooseCursor();
        }
    }

    private void ChooseCursor() => Cursor = PointsHere ? RemoteCursor!.Local : Cursor.Default;

    private void OnCursorUpdated(object? sender, EventArgs e)
    {
        ChooseCursor();
        InvalidateVisual();
    }
}
