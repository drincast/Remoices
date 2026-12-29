namespace Remoices.Viewer.Services;

/// <summary>Donde quedan las grabaciones.</summary>
public interface IVideoFolder
{
    string Path { get; }

    /// <summary>La muestra en el explorador de archivos.</summary>
    Task OpenAsync();
}
