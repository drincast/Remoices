namespace Remoices.Viewer.Services;

public interface IImageSaver
{
    /// <summary>Pregunta dónde guardar y guarda. Devuelve la ruta, o nulo si el usuario canceló.</summary>
    Task<string?> SaveAsync(string suggestedName, byte[] png);
}
