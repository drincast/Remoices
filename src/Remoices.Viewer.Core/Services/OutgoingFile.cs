namespace Remoices.Viewer.Services;

/// <summary>Un archivo del PC que el usuario quiere enviar.</summary>
public sealed record OutgoingFile(string Name, Func<Task<Stream>> OpenAsync)
{
    public bool IsApp => Name.EndsWith(".apk", StringComparison.OrdinalIgnoreCase);
}

public interface IFilePicker
{
    /// <summary>Pregunta qué archivos enviar. Vacío si el usuario canceló.</summary>
    Task<IReadOnlyList<OutgoingFile>> PickAsync();
}
