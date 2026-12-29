using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace RemoteDevices.Link.Files;

/// <summary>Dónde está la carpeta Descargas de esta persona, que se puede mover y cambia de nombre con el idioma.</summary>
public static unsafe partial class DownloadsLocation
{
    public static string Find()
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string? found = OperatingSystem.IsWindows() ? AskWindows() : ReadLinux(ConfigurationFile(home), home);
        return string.IsNullOrEmpty(found) ? Path.Combine(home, "Downloads") : found;
    }

    /// <summary>Los escritorios Linux la apuntan en un archivo con líneas como XDG_DOWNLOAD_DIR="$HOME/Descargas".</summary>
    internal static string? ReadLinux(string file, string home)
    {
        const string key = "XDG_DOWNLOAD_DIR=";
        try
        {
            string? line = File.Exists(file)
                ? File.ReadLines(file).Select(text => text.Trim()).LastOrDefault(text => text.StartsWith(key, StringComparison.Ordinal))
                : null;
            string? path = line?[key.Length..].Trim('"').Replace("$HOME", home, StringComparison.Ordinal);

            // Con la carpeta de la persona a secas, el escritorio dice que no tiene Descargas.
            return path is not null && Path.IsPathRooted(path) && path.TrimEnd('/') != home ? path : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string ConfigurationFile(string home)
    {
        string? folder = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
        return Path.Combine(string.IsNullOrEmpty(folder) ? Path.Combine(home, ".config") : folder, "user-dirs.dirs");
    }

    [SupportedOSPlatform("windows")]
    private static string? AskWindows()
    {
        var downloads = new Guid("374DE290-123F-4565-9164-39C4925E467B");
        nint path = 0;
        try
        {
            return SHGetKnownFolderPath(downloads, 0, 0, &path) >= 0 ? Marshal.PtrToStringUni(path) : null;
        }
        finally
        {
            Marshal.FreeCoTaskMem(path);
        }
    }

    [SupportedOSPlatform("windows")]
    [LibraryImport("shell32")]
    private static partial int SHGetKnownFolderPath(in Guid folder, uint flags, nint token, nint* path);
}
