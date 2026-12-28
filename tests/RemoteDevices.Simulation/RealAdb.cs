using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace RemoteDevices.Simulation;

/// <summary>El adb de verdad, si está instalado, en un puerto aparte para no tocar el servidor de quien prueba.</summary>
public sealed class RealAdb : IAsyncDisposable
{
    public static string? Program { get; } = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
        .Split(Path.PathSeparator)
        .Select(folder => Path.Combine(folder, OperatingSystem.IsWindows() ? "adb.exe" : "adb"))
        .FirstOrDefault(File.Exists);

    public int Port { get; } = FindFreePort();

    public async Task RunAsync(params string[] arguments)
    {
        string[] all = ["-P", Port.ToString(CultureInfo.InvariantCulture), .. arguments];
        using Process process = Process.Start(new ProcessStartInfo(Program!, all)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        await process.WaitForExitAsync().ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        if (Program is not null)
        {
            await RunAsync("kill-server").ConfigureAwait(false);
        }
    }

    private static int FindFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
