using Avalonia.Controls;
using Avalonia.Platform.Storage;
using RemoteDevices.Core;
using RemoteDevices.Viewer.Text;

namespace RemoteDevices.Viewer.Services;

public interface IImageSaver
{
    /// <summary>Pregunta dónde guardar y guarda. Devuelve la ruta, o nulo si el usuario canceló.</summary>
    Task<string?> SaveAsync(string suggestedName, byte[] png);
}

/// <summary>
/// Usa el diálogo del sistema. En un Linux sin diálogo de archivos guarda en Imágenes/RemoteDevices.
/// </summary>
public sealed class ImageSaver(Func<TopLevel?> window) : IImageSaver
{
    public async Task<string?> SaveAsync(string suggestedName, byte[] png)
    {
        if (window()?.StorageProvider is not { CanSave: true } storage)
        {
            return await SaveInPicturesAsync(suggestedName, png);
        }

        using IStorageFile? file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = UiText.SaveTitle,
            SuggestedFileName = suggestedName,
            DefaultExtension = "png",
            FileTypeChoices = [new FilePickerFileType(UiText.PngFiles) { Patterns = ["*.png"], MimeTypes = ["image/png"] }],
            SuggestedStartLocation = await storage.TryGetWellKnownFolderAsync(WellKnownFolder.Pictures),
        });
        if (file is null)
        {
            return null;
        }

        await using (Stream target = await file.OpenWriteAsync())
        {
            await target.WriteAsync(png);
        }

        return file.TryGetLocalPath() ?? file.Name;
    }

    private static async Task<string> SaveInPicturesAsync(string name, byte[] png)
    {
        string pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures, Environment.SpecialFolderOption.Create);
        string folder = Path.Combine(pictures, ProductInfo.Name);
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, name);
        await File.WriteAllBytesAsync(path, png);
        return path;
    }
}
