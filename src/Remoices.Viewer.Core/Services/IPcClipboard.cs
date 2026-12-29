namespace Remoices.Viewer.Services;

/// <summary>El texto copiado en el PC. Se usa desde el hilo de la ventana.</summary>
public interface IPcClipboard
{
    /// <summary>Null si no hay texto copiado, por ejemplo si es una imagen.</summary>
    Task<string?> ReadAsync();

    Task WriteAsync(string text);
}
