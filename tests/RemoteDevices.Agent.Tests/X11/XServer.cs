using System.Diagnostics;

namespace RemoteDevices.Agent.Tests.X11;

/// <summary>Un servidor X de verdad, sin monitor. Sin Xvfb instalado, estas pruebas se omiten.</summary>
public sealed class XServer : IDisposable
{
    public const int Width = 640;
    public const int Height = 480;

    private readonly Process? _process;

    public XServer()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        var start = new ProcessStartInfo("Xvfb", ["-displayfd", "1", "-screen", "0", $"{Width}x{Height}x24", "-nolisten", "tcp", "-noreset"])
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        try
        {
            _process = Process.Start(start)!;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return;
        }

        _process.ErrorDataReceived += (_, _) => { };
        _process.BeginErrorReadLine();
        Name = _process.StandardOutput.ReadLine() is { Length: > 0 } number ? $":{number}" : null;
    }

    /// <summary>Null si no se pudo abrir.</summary>
    public string? Name { get; }

    /// <summary>Cambia el idioma del teclado.</summary>
    public Task UseLayoutAsync(string layout) => RunAsync("setxkbmap", "-display", Name!, layout);

    /// <summary>Parte la pantalla en dos, como si hubiera dos monitores.</summary>
    public async Task SplitAsync(int leftWidth)
    {
        await RunAsync("xrandr", "-d", Name!, "--setmonitor", "izquierda", $"{leftWidth}/100x{Height}/100+0+0", "screen");
        await RunAsync("xrandr", "-d", Name!, "--setmonitor", "derecha", $"{Width - leftWidth}/100x{Height}/100+{leftWidth}+0", "none");
    }

    public Task JoinAsync() => RunAsync("xrandr", "-d", Name!, "--delmonitor", "derecha");

    private static async Task RunAsync(string program, params string[] arguments)
    {
        try
        {
            using Process change = Process.Start(program, arguments);
            await change.WaitForExitAsync(TestContext.Current.CancellationToken);
            Assert.Equal(0, change.ExitCode);
        }
        catch (System.ComponentModel.Win32Exception)
        {
            Assert.Skip($"Falta {program}.");
        }
    }

    public void Dispose()
    {
        if (_process is { HasExited: false })
        {
            _process.Kill();
            _process.WaitForExit();
        }

        _process?.Dispose();
    }
}
