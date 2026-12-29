using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace Remoices.Viewer.Services;

/// <summary>Usa el diálogo del sistema.</summary>
public sealed class FilePicker(Func<TopLevel?> window, string title) : IFilePicker
{
    public async Task<IReadOnlyList<OutgoingFile>> PickAsync()
    {
        if (window()?.StorageProvider is not { CanOpen: true } storage)
        {
            return [];
        }

        IReadOnlyList<IStorageFile> files = await storage.OpenFilePickerAsync(
            new FilePickerOpenOptions { Title = title, AllowMultiple = true });
        return [.. files.Select(ToOutgoing)];
    }

    internal static OutgoingFile ToOutgoing(IStorageFile file) => new(file.Name, file.OpenReadAsync);
}
