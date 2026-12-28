namespace RemoteDevices.Viewer.Services;

/// <summary>Lo que la persona decide compartir entre el móvil y el PC.</summary>
/// <remarks>Con «init» en vez de «set», lo que falta en un archivo de una versión anterior se leería como falso.</remarks>
public sealed record Preferences
{
    /// <summary>Puede llevar contraseñas, así que se puede apagar.</summary>
    public bool ShareClipboard { get; set; } = true;

    /// <summary>El móvil se oye en el PC, y mientras tanto queda en silencio.</summary>
    public bool Sound { get; set; } = true;
}
