using Avalonia;
using Avalonia.Input;
using RemoteDevices.Link.Messages.Input;
using RemoteDevices.Pc;
using PointerButton = RemoteDevices.Link.Messages.Input.PointerButton;

namespace RemoteDevices.Viewer.Video;

/// <summary>
/// Pasa el ratón al otro PC. Lo que empieza dentro de la imagen se sigue aunque el puntero salga de ella, para poder
/// arrastrar hasta el borde.
/// </summary>
internal sealed class PcPointerInput
{
    private readonly PcView _view;
    private readonly HashSet<PointerButton> _down = [];
    private Point _last;

    public PcPointerInput(PcView view)
    {
        _view = view;
        view.PointerPressed += OnPressed;
        view.PointerMoved += OnMoved;
        view.PointerReleased += OnReleased;
        view.PointerCaptureLost += (_, _) => LiftAll();
        view.PointerWheelChanged += OnWheel;
    }

    private PcInput? Pc => _view.Input;

    /// <summary>En qué parte de la imagen cae un punto del control, de 0 a 1. Null si cae fuera o no hay imagen.</summary>
    internal static Point? ToPicture(Point position, Rect area, bool clamp)
    {
        if (area.Width <= 0 || area.Height <= 0 || (!clamp && !area.Contains(position)))
        {
            return null;
        }

        return new Point(
            Math.Clamp((position.X - area.X) / area.Width, 0, 1),
            Math.Clamp((position.Y - area.Y) / area.Height, 0, 1));
    }

    internal static PointerButton? ToRemote(MouseButton button) => button switch
    {
        MouseButton.Left => PointerButton.Left,
        MouseButton.Right => PointerButton.Right,
        MouseButton.Middle => PointerButton.Middle,
        MouseButton.XButton1 => PointerButton.Back,
        MouseButton.XButton2 => PointerButton.Forward,
        _ => null,
    };

    private Point? Locate(PointerEventArgs e, bool clamp) => ToPicture(e.GetPosition(_view), _view.PictureArea, clamp);

    private void OnPressed(object? sender, PointerPressedEventArgs e)
    {
        if (Pc is { } pc
            && Locate(e, clamp: false) is { } point
            && ToRemote(e.GetCurrentPoint(_view).Properties.PointerUpdateKind.GetMouseButton()) is { } button)
        {
            _view.Focus(); // desde aquí el teclado también va al otro PC
            _last = point;
            _down.Add(button);
            pc.Press(button, isDown: true, point.X, point.Y, PcKeyboardInput.ToRemote(e.KeyModifiers));
            e.Handled = true;
        }
    }

    private void OnMoved(object? sender, PointerEventArgs e)
    {
        if (Pc is { } pc && Locate(e, clamp: _down.Count > 0) is { } point && point != _last)
        {
            _last = point;
            pc.Move(point.X, point.Y, PcKeyboardInput.ToRemote(e.KeyModifiers));
        }
    }

    private void OnReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (ToRemote(e.InitialPressMouseButton) is { } button && _down.Remove(button))
        {
            _last = Locate(e, clamp: true) ?? _last;
            Pc?.Press(button, isDown: false, _last.X, _last.Y, PcKeyboardInput.ToRemote(e.KeyModifiers));
            e.Handled = true;
        }
    }

    /// <summary>Otra ventana se quedó con el ratón: ningún botón puede quedar apretado allí.</summary>
    private void LiftAll()
    {
        foreach (PointerButton button in _down)
        {
            Pc?.Press(button, isDown: false, _last.X, _last.Y, HeldKeys.None);
        }

        _down.Clear();
    }

    private void OnWheel(object? sender, PointerWheelEventArgs e)
    {
        if (Pc is { } pc && Locate(e, clamp: false) is { } point)
        {
            // Avalonia cuenta los pasos de lado al revés: positivo es hacia la izquierda.
            pc.Turn(-e.Delta.X, e.Delta.Y, point.X, point.Y, PcKeyboardInput.ToRemote(e.KeyModifiers));
            e.Handled = true;
        }
    }
}
