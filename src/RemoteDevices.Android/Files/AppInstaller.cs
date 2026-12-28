using System.Globalization;
using System.Text;
using RemoteDevices.Adb;

namespace RemoteDevices.Android.Files;

public interface IAppInstaller
{
    /// <summary>
    /// Instala un APK, o actualiza la app si ya está, conservando sus datos. No pregunta: quien llama debe tener
    /// el permiso del usuario.
    /// </summary>
    Task InstallAsync(string serial, Stream apk, IProgress<long>? progress = null, CancellationToken cancellation = default);
}

/// <summary>Android no quiso instalar la app.</summary>
public sealed class AppInstallException : AdbException
{
    public AppInstallException()
    {
    }

    public AppInstallException(string message)
        : base(message)
    {
    }

    public AppInstallException(string message, Exception inner)
        : base(message, inner)
    {
    }

    /// <summary>Código de Android, por ejemplo INSTALL_FAILED_VERSION_DOWNGRADE.</summary>
    public string Code { get; init; } = string.Empty;
}

/// <summary>Entrega el APK al instalador de Android por su entrada estándar, sin dejar una copia en el móvil.</summary>
public sealed class AppInstaller(IAdbClient adb) : IAppInstaller
{
    public async Task InstallAsync(
        string serial, Stream apk, IProgress<long>? progress = null, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(apk);
        string command = string.Create(CultureInfo.InvariantCulture, $"cmd package install -r -S {apk.Length}");
        Stream connection = await adb.ExecuteAsync(serial, command, cancellation).ConfigureAwait(false);
        await using (connection.ConfigureAwait(false))
        {
            using var reader = new StreamReader(connection, Encoding.UTF8, leaveOpen: true);

            // Se lee a la vez: si Android rechaza la app antes de recibirla entera, contesta y deja de escuchar.
            Task<string> answer = reader.ReadToEndAsync(cancellation);
            var source = new ProgressStream(apk, progress);
            await using (source.ConfigureAwait(false))
            {
                try
                {
                    await source.CopyToAsync(connection, cancellation).ConfigureAwait(false);
                }
                catch (IOException) when (!cancellation.IsCancellationRequested)
                {
                    // La respuesta explica por qué.
                }
            }

            Check(await answer.ConfigureAwait(false));
        }
    }

    // "Success", o "Failure [INSTALL_FAILED_VERSION_DOWNGRADE: Downgrade detected…]".
    private static void Check(string answer)
    {
        string text = answer.Trim();
        if (text.Contains("Success", StringComparison.Ordinal))
        {
            return;
        }

        int start = text.IndexOf("INSTALL_", StringComparison.Ordinal);
        string code = start < 0 ? string.Empty : string.Concat(text[start..].TakeWhile(c => char.IsAsciiLetterOrDigit(c) || c == '_'));
        throw new AppInstallException(text.Length == 0 ? "El móvil cortó la instalación." : text) { Code = code };
    }
}
