namespace RemoteDevices.Viewer.Services;

/// <summary>Lo que la persona decide compartir entre este PC y el móvil u otro PC.</summary>
/// <remarks>Con «init» en vez de «set», lo que falta en un archivo de una versión anterior se leería como falso.</remarks>
public sealed record Preferences
{
    /// <summary>Vale para el móvil y para otro PC. Puede llevar contraseñas, así que se puede apagar.</summary>
    public bool ShareClipboard { get; set; } = true;

    /// <summary>El móvil se oye en el PC, y mientras tanto queda en silencio.</summary>
    public bool Sound { get; set; } = true;
}
