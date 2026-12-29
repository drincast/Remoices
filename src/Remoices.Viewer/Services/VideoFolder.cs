using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Remoices.Core;

namespace Remoices.Viewer.Services;

/// <summary>La carpeta de la app dentro de Videos.</summary>
public sealed class VideoFolder(Func<TopLevel?> window) : IVideoFolder
{
    public string Path { get; } = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyVideos, Environment.SpecialFolderOption.DoNotVerify) is { Length: > 0 } videos
            ? videos
            : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        ProductInfo.Name);

    public async Task OpenAsync()
    {
        if (window() is { } top)
        {
            await top.Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(Path));
        }
    }
}
