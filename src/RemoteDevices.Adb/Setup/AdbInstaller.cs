using System.IO.Compression;
using System.Security.Cryptography;

namespace RemoteDevices.Adb.Setup;

public interface IAdbInstaller
{
    bool IsSupported { get; }

    /// <summary>Baja adb, comprueba su SHA-256 y lo deja en la carpeta de la app.</summary>
    Task InstallAsync(CancellationToken cancellation = default);
}

/// <summary>Solo se usa cuando el usuario lo pide, después de ver de dónde sale y qué términos tiene.</summary>
public sealed class AdbInstaller(HttpClient http, AdbDownload? download, string toolsFolder) : IAdbInstaller
{
    public bool IsSupported => download is not null;

    public async Task InstallAsync(CancellationToken cancellation = default)
    {
        if (download is null)
        {
            throw new AdbException("No hay una descarga de adb para este sistema.");
        }

        byte[] package = await http.GetByteArrayAsync(download.Address, cancellation).ConfigureAwait(false);
        string actual = Convert.ToHexStringLower(SHA256.HashData(package));
        if (actual != download.Sha256)
        {
            throw new AdbException("El archivo descargado no coincide con el esperado y se descartó.");
        }

        // Se extrae aparte y se mueve al final, para no dejar una copia a medias.
        string target = Path.Combine(toolsFolder, "platform-tools");
        string temporary = Path.Combine(toolsFolder, "temp-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temporary);
        try
        {
            using (var archive = new ZipArchive(new MemoryStream(package)))
            {
                await archive.ExtractToDirectoryAsync(temporary, cancellation).ConfigureAwait(false);
            }

            string extracted = Path.Combine(temporary, "platform-tools");
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(
                    Path.Combine(extracted, AdbLocator.FileName),
                    UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }

            if (Directory.Exists(target))
            {
                Directory.Delete(target, recursive: true);
            }

            Directory.Move(extracted, target);
        }
        finally
        {
            Directory.Delete(temporary, recursive: true);
        }
    }
}
