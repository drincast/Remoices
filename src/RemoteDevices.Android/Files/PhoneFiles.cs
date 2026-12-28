using System.Net.Sockets;
using RemoteDevices.Adb;

namespace RemoteDevices.Android.Files;

public interface IPhoneFiles
{
    /// <summary>
    /// Copia un archivo a Descargas sin reemplazar ninguno. Devuelve el nombre con el que quedó.
    /// </summary>
    /// <param name="serial">Móvil que lo recibe.</param>
    /// <param name="name">Nombre original.</param>
    /// <param name="content">Lo que se copia.</param>
    /// <param name="progress">Recibe los bytes enviados hasta el momento.</param>
    /// <param name="cancellation">Si se cancela, no queda nada en el móvil.</param>
    Task<string> SendAsync(
        string serial, string name, Stream content, IProgress<long>? progress = null, CancellationToken cancellation = default);
}

/// <summary>
/// Copia primero con un nombre temporal y al final lo cambia, así un envío a medias nunca parece un archivo
/// bueno. El cambio de nombre falla si ya existe uno igual, y entonces se prueba "nombre (1)".
/// </summary>
public sealed class PhoneFiles(IAdbClient adb) : IPhoneFiles
{
    public const string Folder = "/sdcard/Download";
    private const int MaxNames = 1000;
    private static readonly TimeSpan ExtraTime = TimeSpan.FromSeconds(5);

    public async Task<string> SendAsync(
        string serial, string name, Stream content, IProgress<long>? progress = null, CancellationToken cancellation = default)
    {
        string temporary = $"{Folder}/.remotedevices-{Guid.NewGuid():N}.tmp";
        string final;
        try
        {
            var source = new ProgressStream(content, progress);
            await using (source.ConfigureAwait(false))
            {
                await adb.PushAsync(serial, source, temporary, cancellation).ConfigureAwait(false);
            }

            final = await RenameAsync(serial, temporary, PhoneFileName.Clean(name), cancellation).ConfigureAwait(false);
        }
        catch
        {
            await TryRunAsync(serial, $"rm -f {Shell.Quote(temporary)}").ConfigureAwait(false);
            throw;
        }

        // Para que salga en la galería y en la app de archivos sin reiniciar el móvil. El archivo ya está allí.
        string address = "file://" + Uri.EscapeDataString($"{Folder}/{final}").Replace("%2F", "/", StringComparison.Ordinal);
        await TryRunAsync(serial, $"am broadcast -a android.intent.action.MEDIA_SCANNER_SCAN_FILE -d {Shell.Quote(address)}")
            .ConfigureAwait(false);
        return final;
    }

    private async Task<string> RenameAsync(string serial, string temporary, string name, CancellationToken cancellation)
    {
        for (int number = 0; number < MaxNames; number++)
        {
            string candidate = PhoneFileName.Numbered(name, number);
            string answer = await adb.ExecuteTextAsync(serial, MoveCommand(temporary, $"{Folder}/{candidate}"), cancellation)
                .ConfigureAwait(false);
            switch (answer.Trim())
            {
                case "moved":
                    return candidate;
                case "exists":
                    continue;
                default:
                    throw new AdbException($"No se pudo guardar el archivo en el móvil: {answer.Trim()}");
            }
        }

        throw new AdbException($"Ya hay demasiados archivos llamados '{name}' en el móvil.");
    }

    /// <summary>"mv -n" no reemplaza aunque el archivo aparezca justo después de mirar si existe.</summary>
    internal static string MoveCommand(string from, string to)
    {
        (string source, string target) = (Shell.Quote(from), Shell.Quote(to));
        return $"if [ -e {target} ]; then echo exists; elif mv -n {source} {target} && [ ! -e {source} ]; then echo moved; else echo failed; fi";
    }

    /// <summary>Órdenes que ayudan, pero cuyo fallo no cambia el resultado.</summary>
    private async Task TryRunAsync(string serial, string command)
    {
        using var limit = new CancellationTokenSource(ExtraTime);
        try
        {
            await adb.ExecuteTextAsync(serial, command, limit.Token).ConfigureAwait(false);
        }
        catch (Exception error) when (error is AdbException or IOException or SocketException or OperationCanceledException)
        {
            // Se perdió la conexión o el móvil está ocupado.
        }
    }
}
