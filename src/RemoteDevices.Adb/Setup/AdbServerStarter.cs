using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Net.Sockets;
using Microsoft.Extensions.Logging;

namespace RemoteDevices.Adb.Setup;

public interface IAdbServerStarter
{
    /// <summary>Deja un servidor adb en marcha. Si ya hay uno, por ejemplo el de Android Studio, usa ese.</summary>
    Task EnsureStartedAsync(CancellationToken cancellation = default);
}

/// <inheritdoc cref="IAdbServerStarter"/>
public sealed class AdbServerStarter(IAdbClient client, AdbLocator locator, AdbEndpoint endpoint, ILogger logger)
    : IAdbServerStarter
{
    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(20);

    public async Task EnsureStartedAsync(CancellationToken cancellation = default)
    {
        if (await IsRunningAsync(cancellation).ConfigureAwait(false))
        {
            return;
        }

        string adb = locator.Find() ?? throw new AdbNotFoundException();
        logger.LogInformation("Iniciando el servidor adb con {Path}", adb);
        await RunAsync(adb, cancellation).ConfigureAwait(false);
        if (!await IsRunningAsync(cancellation).ConfigureAwait(false))
        {
            throw new AdbException("adb se ejecutó, pero su servidor no responde.");
        }
    }

    private async Task<bool> IsRunningAsync(CancellationToken cancellation)
    {
        try
        {
            await client.GetServerVersionAsync(cancellation).ConfigureAwait(false);
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }

    private async Task RunAsync(string adb, CancellationToken cancellation)
    {
        // No se redirige la salida: el servidor queda en segundo plano y la heredaría abierta.
        var start = new ProcessStartInfo(adb) { UseShellExecute = false, CreateNoWindow = true };
        start.ArgumentList.Add("-P");
        start.ArgumentList.Add(endpoint.Port.ToString(CultureInfo.InvariantCulture));
        start.ArgumentList.Add("start-server");

        // Algunas versiones solo buscan móviles en la red con Bonjour, que en Windows y Linux no suele estar.
        start.Environment.TryAdd("ADB_MDNS_OPENSCREEN", "1");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(StartTimeout);
        try
        {
            using Process process = Process.Start(start) ?? throw new AdbException("No se pudo ejecutar adb.");
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            if (process.ExitCode != 0)
            {
                throw new AdbException($"adb no pudo iniciar su servidor (código {process.ExitCode}).");
            }
        }
        catch (Win32Exception error)
        {
            throw new AdbException($"No se pudo ejecutar adb: {error.Message}", error);
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            throw new AdbException("adb tardó demasiado en iniciar su servidor.");
        }
    }
}
