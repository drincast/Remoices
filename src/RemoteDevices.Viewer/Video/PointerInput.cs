using Avalonia;
using Avalonia.Input;
using RemoteDevices.Scrcpy.Control;

namespace RemoteDevices.Viewer.Video;

/// <summary>
/// Convierte el ratón, o los dedos si el PC tiene pantalla táctil, en toques sobre el móvil. Un toque que
/// empieza en la imagen se sigue aunque el puntero salga de ella, como un dedo que llega al borde.
/// </summary>
internal sealed class PointerInput
{
    private const int MouseFinger = 0;

    private readonly VideoView _view;
    private readonly Dictionary<int, ScreenPoint> _down = [];

    public PointerInput(VideoView view)
    {
        _view = view;
        view.PointerPressed += OnPressed;
        view.PointerMoved += OnMoved;
        view.PointerReleased += OnReleased;
        view.PointerCaptureLost += (_, e) => Lift(FingerOf(e.Pointer));
        view.PointerWheelChanged += OnWheel;
    }

    private IPhoneControl? Phone => _view.Phone;

    /// <summary>Pasa un punto del control a píxeles del video. Null si aún no hay imagen, o si cae fuera de ella.</summary>
    internal static ScreenPoint? ToScreen(Point position, Rect area, PixelSize picture, bool clamp)
    {
        if (area.Width <= 0 || area.Height <= 0 || (!clamp && !area.Contains(position)))
        {
            return null;
        }

        int Scale(double value, double size, int pixels) => Math.Clamp((int)Math.Floor(value / size * pixels), 0, pixels - 1);
        return new ScreenPoint(
            Scale(position.X - area.X, area.Width, picture.Width),
            Scale(position.Y - area.Y, area.Height, picture.Height),
            picture.Width,
            picture.Height);
    }

    // Cada dedo de una pantalla táctil trae su número. El ratón es siempre el mismo.
    private static int FingerOf(IPointer pointer) => pointer.Type == PointerType.Mouse ? MouseFinger : pointer.Id + 1;

    private ScreenPoint? Locate(PointerEventArgs e, bool clamp) =>
        ToScreen(e.GetPosition(_view), _view.PictureArea, _view.Surface?.Size ?? default, clamp);

    private void OnPressed(object? sender, PointerPressedEventArgs e)
    {
        if (Phone is not { } phone || Locate(e, clamp: false) is not { } point)
        {
            return;
        }

        _view.Focus(); // desde aquí el teclado también va al móvil
        e.Handled = true;
        switch (e.GetCurrentPoint(_view).Properties.PointerUpdateKind)
        {
            case PointerUpdateKind.LeftButtonPressed:
                int finger = FingerOf(e.Pointer);
                _down[finger] = point;
                phone.Touch(TouchAction.Down, finger, point);
                break;
            case PointerUpdateKind.RightButtonPressed:
                phone.Press(PhoneKey.Back);
                break;
            case PointerUpdateKind.MiddleButtonPressed:
                phone.Press(PhoneKey.Home);
                break;
        }
    }

    private void OnMoved(object? sender, PointerEventArgs e)
    {
        int finger = FingerOf(e.Pointer);
        if (_down.TryGetValue(finger, out ScreenPoint last) && Locate(e, clamp: true) is { } point && point != last)
        {
            _down[finger] = point;
            Phone?.Touch(TouchAction.Move, finger, point);
        }
    }

    private void OnReleased(object? sender, PointerReleasedEventArgs e)
    {
        int finger = FingerOf(e.Pointer);
        if (e.InitialPressMouseButton == MouseButton.Left && _down.TryGetValue(finger, out ScreenPoint last))
        {
            _down[finger] = Locate(e, clamp: true) ?? last;
            Lift(finger);
            e.Handled = true;
        }
    }

    /// <summary>También llega aquí si otra ventana se queda con el ratón: el dedo no puede quedar apoyado.</summary>
    private void Lift(int finger)
    {
        if (_down.Remove(finger, out ScreenPoint point))
        {
            Phone?.Touch(TouchAction.Up, finger, point);
        }
    }

    private void OnWheel(object? sender, PointerWheelEventArgs e)
    {
        if (Phone is { } phone && Locate(e, clamp: false) is { } point)
        {
            // Avalonia cuenta los pasos de lado al revés: positivo es hacia la izquierda.
            phone.Scroll(point, -e.Delta.X, e.Delta.Y);
            e.Handled = true;
        }
    }
}
