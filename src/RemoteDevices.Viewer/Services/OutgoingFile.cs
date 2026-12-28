using Avalonia.Controls;
using Avalonia.Platform.Storage;
using RemoteDevices.Viewer.Text;

namespace RemoteDevices.Viewer.Services;

/// <summary>Un archivo del PC que el usuario quiere llevar al móvil.</summary>
public sealed record OutgoingFile(string Name, Func<Task<Stream>> OpenAsync)
{
    public bool IsApp => Name.EndsWith(".apk", StringComparison.OrdinalIgnoreCase);

    public static OutgoingFile From(IStorageFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return new OutgoingFile(file.Name, file.OpenReadAsync);
    }
}

public interface IFilePicker
{
    /// <summary>Pregunta qué archivos enviar. Vacío si el usuario canceló.</summary>
    Task<IReadOnlyList<OutgoingFile>> PickAsync();
}

/// <summary>Usa el diálogo del sistema.</summary>
public sealed class FilePicker(Func<TopLevel?> window) : IFilePicker
{
    public async Task<IReadOnlyList<OutgoingFile>> PickAsync()
    {
        if (window()?.StorageProvider is not { CanOpen: true } storage)
        {
            return [];
        }

        IReadOnlyList<IStorageFile> files = await storage.OpenFilePickerAsync(
            new FilePickerOpenOptions { Title = UiText.SendTitle, AllowMultiple = true });
        return [.. files.Select(OutgoingFile.From)];
    }
}
