using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using RemoteDevices.Agent.Linux.Clipboard;
using RemoteDevices.Link.Messages.Clipboard;

#pragma warning disable CA1416 // solo se usa con un Xvfb abierto

namespace RemoteDevices.Agent.Tests.X11;

/// <summary>Copiar y pegar con otro programa, en un servidor X de verdad.</summary>
public sealed class X11ClipboardTests : IDisposable
{
    private const string Sample = "contraseña: ¿sí?\n\t日本 😀";

    private readonly XServer _server = new();

    public X11ClipboardTests() => Assert.SkipWhen(_server.Name is null, "Falta Xvfb.");

    public void Dispose() => _server.Dispose();

    [Fact]
    public async Task Text_goes_both_ways()
    {
        using X11Clipboard here = Open(out ConcurrentQueue<string> seen);
        using X11Clipboard other = Open(out ConcurrentQueue<string> otherSeen);

        other.Write(Sample);
        await AgentFixture.EventuallyAsync(() => seen.Contains(Sample));
        here.Write("de vuelta");
        await AgentFixture.EventuallyAsync(() => otherSeen.Contains("de vuelta"));

        // Lo que pone uno mismo no vuelve como si fuera nuevo.
        Assert.Equal([Sample], seen);
        Assert.Equal(ClipboardState.Ready, here.State);
    }

    [Fact]
    public async Task Nothing_is_looked_at_while_it_is_off()
    {
        using X11Clipboard here = Open(out ConcurrentQueue<string> seen);
        using X11Clipboard other = Open(out _);
        here.Watch(false);
        other.Write("privado");
        await Task.Delay(300, TestContext.Current.CancellationToken);

        here.Watch(true);
        await Task.Delay(300, TestContext.Current.CancellationToken);
        Assert.Empty(seen);

        other.Write("para compartir");
        await AgentFixture.EventuallyAsync(() => !seen.IsEmpty);
        Assert.Equal(["para compartir"], seen);
    }

    [Theory]
    [InlineData(100)]
    [InlineData(ClipboardText.MaximumBytes)]
    public async Task Another_program_copies_and_pastes_the_same(int length)
    {
        string text = string.Concat(Enumerable.Repeat(Sample, length / Encoding.UTF8.GetByteCount(Sample)));
        using X11Clipboard here = Open(out ConcurrentQueue<string> seen);

        await XclipAsync(text, "-i");
        await AgentFixture.EventuallyAsync(() => !seen.IsEmpty);
        Assert.Equal(text, seen.Single());

        here.Write(text + "!");
        await Task.Delay(100, TestContext.Current.CancellationToken);
        here.Watch(false); // lo que se dejó puesto sigue ahí
        Assert.Equal(text + "!", await XclipAsync(null, "-o", "-t", "UTF8_STRING"));
        Assert.Contains("UTF8_STRING", await XclipAsync(null, "-o", "-t", "TARGETS"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Something_huge_is_reported_as_too_long_and_does_not_get_in_the_way()
    {
        using X11Clipboard here = Open(out ConcurrentQueue<string> seen);

        await XclipAsync(new string('x', 5 * ClipboardText.MaximumBytes), "-i");
        await AgentFixture.EventuallyAsync(() => !seen.IsEmpty);
        Assert.Null(ClipboardText.From(seen.Single()));

        await XclipAsync("corto", "-i");
        await AgentFixture.EventuallyAsync(() => seen.Contains("corto"));
    }

    [Fact]
    public async Task A_copied_picture_is_not_text()
    {
        using X11Clipboard here = Open(out ConcurrentQueue<string> seen);

        await XclipAsync("no es una imagen", "-i", "-t", "image/png");
        await Task.Delay(300, TestContext.Current.CancellationToken);
        Assert.Empty(seen);

        await XclipAsync("texto", "-i");
        await AgentFixture.EventuallyAsync(() => seen.Contains("texto"));
    }

    [Fact]
    public async Task Without_a_server_it_says_so()
    {
        using var clipboard = new X11Clipboard(":9999");
        clipboard.Watch(true);
        await AgentFixture.EventuallyAsync(() => clipboard.State == ClipboardState.Unavailable);
    }

    private X11Clipboard Open(out ConcurrentQueue<string> seen)
    {
        var clipboard = new X11Clipboard(_server.Name);
        var all = new ConcurrentQueue<string>();
        clipboard.Copied += all.Enqueue;
        clipboard.Watch(true);
        Thread.Sleep(150); // que ya esté mirando
        seen = all;
        return clipboard;
    }

    private async Task<string> XclipAsync(string? input, params string[] arguments)
    {
        var start = new ProcessStartInfo("xclip", ["-display", _server.Name!, "-selection", "clipboard", .. arguments])
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = input is null,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = input is null ? Encoding.UTF8 : null,
        };
        try
        {
            using Process process = Process.Start(start)!;
            await process.StandardInput.WriteAsync(input);
            process.StandardInput.Close();
            string output = input is null ? await process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken) : "";
            await process.WaitForExitAsync(TestContext.Current.CancellationToken);
            Assert.Equal(0, process.ExitCode);
            return output;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            Assert.Skip("Falta xclip.");
            return "";
        }
    }
}
