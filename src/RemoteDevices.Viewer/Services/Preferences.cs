namespace RemoteDevices.Viewer.Services;

/// <summary>Lo que la persona decide compartir entre el móvil y el PC.</summary>
public sealed record Preferences
{
    /// <summary>Puede llevar contraseñas, así que se puede apagar.</summary>
    public bool ShareClipboard { get; init; } = true;
}
