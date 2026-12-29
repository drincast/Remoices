using System.Collections.Concurrent;
using Microsoft.Extensions.Logging.Abstractions;
using RemoteDevices.Agent.Linux.Clipboard;
using RemoteDevices.Agent.Linux.Portal;
using RemoteDevices.Link.Messages.Clipboard;

#pragma warning disable CA1416 // solo corren con un dbus-daemon abierto

namespace RemoteDevices.Agent.Tests.Wayland;

/// <summary>Copiar y pegar con el permiso del escritorio, contra un portal inventado.</summary>
public sealed class WaylandClipboardTests : IDisposable
{
    private readonly TempFolder _folder = new();
    private readonly ConcurrentQueue<string> _copied = new();

    private static CancellationToken Limit => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Dispose();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Reads_a_text_that_somebody_copies(bool wrapped)
    {
        await using FakePortal portal = await FakePortal.StartAsync();
        WaylandClipboard clipboard = Open(portal);

        portal.Copy("año €", wrapped: wrapped);

        await AgentFixture.EventuallyAsync(() => !_copied.IsEmpty);
        Assert.Equal(["año €"], _copied);
        Assert.Equal(ClipboardState.Ready, clipboard.State);
    }

    [Fact]
    public async Task Reads_a_long_text_whole()
    {
        await using FakePortal portal = await FakePortal.StartAsync();
        Open(portal);
        string text = new('x', 1_000_000);

        portal.Copy(text);

        await AgentFixture.EventuallyAsync(() => !_copied.IsEmpty);
        Assert.Equal([text], _copied);
    }

    /// <summary>
    /// GNOME avisa de lo copiado justo cuando contesta con la tubería de las imágenes. Con Tmds.DBus.Protocol 0.94 el aviso le
    /// tiraba la tubería al que venía detrás, y se caía todo.
    /// </summary>
    [Fact]
    public async Task A_pipe_that_arrives_right_behind_a_signal_is_not_lost()
    {
        await using FakePortal portal = await FakePortal.StartAsync();
        WaylandDesktop desktop = Desktop(portal);
        using IDisposable screen = desktop.Use();
        PortalClipboard clipboard = desktop.Open(_ => { }, Limit).Clipboard!;
        portal.IsChatty = true;

        for (int time = 0; time < 200; time++)
        {
            Assert.Equal("año €", await clipboard.ReadAsync(100));
        }
    }

    [Fact]
    public async Task Does_not_read_a_picture_nor_what_it_put_itself()
    {
        await using FakePortal portal = await FakePortal.StartAsync();
        Open(portal);

        portal.Copy("dibujo", "image/png");
        portal.Copy("propio", isOurs: true);
        portal.Copy("ajeno");

        await AgentFixture.EventuallyAsync(() => !_copied.IsEmpty);
        Assert.Equal(["ajeno"], _copied);
        Assert.Single(portal.Calls, call => call == "SelectionRead");
    }

    [Fact]
    public async Task Does_not_read_anything_when_it_is_off()
    {
        await using FakePortal portal = await FakePortal.StartAsync();
        WaylandDesktop desktop = Desktop(portal);
        using IDisposable screen = desktop.Use();
        WaylandClipboard clipboard = Open(desktop);
        clipboard.Watch(false);

        portal.Copy("secreto");

        // Lo que el portal contesta a esto llega detrás del aviso.
        await desktop.Session!.Clipboard!.OfferAsync("nada");

        Assert.DoesNotContain("SelectionRead", portal.Calls);
        Assert.Empty(_copied);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(1_000_000)]
    public async Task Gives_its_text_each_time_that_somebody_pastes(int length)
    {
        await using FakePortal portal = await FakePortal.StartAsync();
        WaylandClipboard clipboard = Open(portal);
        string text = new string('x', length) + "ñ";

        clipboard.Write(text);
        await AgentFixture.EventuallyAsync(() => portal.Calls.Contains("SetSelection"));
        for (int time = 0; time < 2; time++)
        {
            portal.Paste();
            await AgentFixture.EventuallyAsync(() => portal.Pasted is not null);
            Assert.Equal((text, true), portal.Pasted);
        }
    }

    [Fact]
    public async Task Gives_nothing_after_somebody_else_copies()
    {
        await using FakePortal portal = await FakePortal.StartAsync();
        WaylandClipboard clipboard = Open(portal);
        clipboard.Write("viejo");
        await AgentFixture.EventuallyAsync(() => portal.Calls.Contains("SetSelection"));
        portal.Copy("nuevo");
        await AgentFixture.EventuallyAsync(() => !_copied.IsEmpty);

        portal.Paste();

        await AgentFixture.EventuallyAsync(() => portal.Pasted is not null);
        Assert.Equal(("", false), portal.Pasted);
    }

    [Fact]
    public async Task Keeps_what_arrives_before_the_permission()
    {
        await using FakePortal portal = await FakePortal.StartAsync();
        WaylandDesktop desktop = Desktop(portal);
        var clipboard = new WaylandClipboard(desktop);
        clipboard.Watch(true);
        clipboard.Write("pronto");

        desktop.Open(_ => { }, Limit);

        await AgentFixture.EventuallyAsync(() => portal.Calls.Contains("SetSelection"));
        portal.Paste();
        await AgentFixture.EventuallyAsync(() => portal.Pasted is not null);
        Assert.Equal(("pronto", true), portal.Pasted);
    }

    [Theory]
    [InlineData(false, false)] // un escritorio viejo
    [InlineData(true, false)] // la persona no quiso
    public async Task Says_when_the_desktop_does_not_share_it(bool exists, bool allowed)
    {
        await using FakePortal portal = await FakePortal.StartAsync();
        portal.Clipboard = (exists, allowed);
        WaylandDesktop desktop = Desktop(portal);
        var clipboard = new WaylandClipboard(desktop);
        int changes = 0;
        clipboard.StateChanged += () => changes++;
        clipboard.Watch(true);

        PortalSession session = desktop.Open(_ => { }, Limit);
        clipboard.Write("nada");

        Assert.True(session.CanControl);
        Assert.Equal(ClipboardState.Unavailable, clipboard.State);
        Assert.Equal(1, changes);
        Assert.DoesNotContain("SetSelection", portal.Calls);
    }

    private WaylandDesktop Desktop(FakePortal portal) => new(_folder.File("permiso"), NullLogger.Instance, portal.Address);

    private WaylandClipboard Open(FakePortal portal) => Open(Desktop(portal));

    private WaylandClipboard Open(WaylandDesktop desktop)
    {
        var clipboard = new WaylandClipboard(desktop);
        clipboard.Copied += _copied.Enqueue;
        clipboard.Watch(true);
        desktop.Open(_ => { }, Limit);
        return clipboard;
    }
}
