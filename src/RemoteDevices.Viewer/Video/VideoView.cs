using System.Windows.Input;
using Avalonia;
using RemoteDevices.Scrcpy.Control;

namespace RemoteDevices.Viewer.Video;

/// <summary>La pantalla del móvil. Le pasa lo que se haga sobre ella.</summary>
public sealed class VideoView : PictureView
{
    public static readonly StyledProperty<IPhoneControl?> PhoneProperty =
        AvaloniaProperty.Register<VideoView, IPhoneControl?>(nameof(Phone));

    public static readonly StyledProperty<ICommand?> PasteCommandProperty =
        AvaloniaProperty.Register<VideoView, ICommand?>(nameof(PasteCommand));

    public VideoView()
    {
        _ = new PointerInput(this);
        _ = new KeyboardInput(this);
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
}
