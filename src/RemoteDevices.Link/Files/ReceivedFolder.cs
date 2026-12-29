using RemoteDevices.Core;

namespace RemoteDevices.Link.Files;

/// <summary>Donde quedan los archivos que llegan de otro PC. Nunca pisa uno que ya esté.</summary>
public sealed class ReceivedFolder(string path)
{
    /// <summary>Que quepa justo no basta: un disco lleno del todo estropea el resto del sistema.</summary>
    private const long KeepFree = 64L * 1024 * 1024;

    public string Path { get; } = path;

    /// <summary>Una carpeta propia dentro de Descargas: es fácil de encontrar y no se mezcla con lo que baja el navegador.</summary>
    public static ReceivedFolder ForCurrentUser() => new(System.IO.Path.Combine(DownloadsLocation.Find(), ProductInfo.Name));

    /// <summary>Si no se puede saber, se intenta.</summary>
    public bool HasRoom(long size)
    {
        try
        {
            Directory.CreateDirectory(Path);
            string where = OperatingSystem.IsWindows() ? System.IO.Path.GetPathRoot(System.IO.Path.GetFullPath(Path))! : Path;
            return new DriveInfo(where).AvailableFreeSpace - KeepFree >= size;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return true;
        }
    }

    /// <summary>Empieza un archivo. Hasta que esté entero tiene otro nombre, para que nadie lo abra a medias.</summary>
    /// <param name="name">Ya limpio.</param>
    /// <exception cref="IOException">No se puede escribir ahí.</exception>
    public ArrivingFile Create(string name)
    {
        Directory.CreateDirectory(Path);
        string temporary = System.IO.Path.Combine(Path, $"{Guid.NewGuid():N}.incompleto");
        return new ArrivingFile(
            Path, name, temporary, new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, bufferSize: 0, useAsync: true));
    }
}

/// <summary>Un archivo que está llegando. Si se desecha sin terminar, no queda nada.</summary>
public sealed class ArrivingFile : IAsyncDisposable
{
    private readonly string _folder;
    private readonly string _name;
    private readonly string _temporary;
    private bool _complete;

    internal ArrivingFile(string folder, string name, string temporary, FileStream content) =>
        (_folder, _name, _temporary, Content) = (folder, name, temporary, content);

    public FileStream Content { get; }

    /// <summary>Le pone su nombre, o el primero libre con un número detrás.</summary>
    /// <returns>Cómo quedó.</returns>
    public async Task<string> CompleteAsync()
    {
        await Content.DisposeAsync().ConfigureAwait(false);
        for (int number = 0; ; number++)
        {
            string name = SafeFileName.Numbered(_name, number);
            string target = Path.Combine(_folder, name);
            try
            {
                File.Move(_temporary, target, overwrite: false);
                _complete = true;
                return name;
            }
            catch (IOException) when (number < 10_000 && Path.Exists(target))
            {
                // Ya hay uno. Se conservan los dos.
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        await Content.DisposeAsync().ConfigureAwait(false);
        if (!_complete)
        {
            try
            {
                File.Delete(_temporary);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // El nombre ya dice que está incompleto.
            }
        }
    }
}
