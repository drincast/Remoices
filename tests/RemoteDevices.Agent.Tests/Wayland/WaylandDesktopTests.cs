using System.Collections.Concurrent;
using Microsoft.Extensions.Logging.Abstractions;
using RemoteDevices.Agent.Core.Input;
using RemoteDevices.Agent.Core.Screen;
using RemoteDevices.Agent.Linux.Input;
using RemoteDevices.Agent.Linux.Portal;
using RemoteDevices.Agent.Linux.Screen;
using RemoteDevices.Link.Messages.Input;
using RemoteDevices.Link.Messages.Screen;

#pragma warning disable CA1416 // solo corren con un dbus-daemon abierto

namespace RemoteDevices.Agent.Tests.Wayland;

/// <summary>El permiso, el ratón y el teclado contra un portal inventado que habla por un bus de verdad.</summary>
public sealed class WaylandDesktopTests : IDisposable
{
    private readonly TempFolder _folder = new();

    private string Permission => _folder.File("permiso");

    private static CancellationToken Limit => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task Asks_once_and_shares_the_permission_until_nobody_uses_it()
    {
        await using FakePortal portal = await FakePortal.StartAsync();
        WaylandDesktop desktop = Desktop(portal);
        IDisposable first = desktop.Use();
        IDisposable second = desktop.Use();

        PortalSession session = desktop.Open(_ => { }, Limit);
        Assert.Same(session, desktop.Open(_ => { }, Limit));
        Assert.Equal([7u, 8u], session.Screens.Select(screen => screen.Node));
        Assert.True(session.CanControl);
        Assert.True(session.HasCursorApart);
        Assert.Equal(["CreateSession", "SelectDevices", "SelectSources", "RequestClipboard", "Start"], portal.Calls);

        first.Dispose();
        first.Dispose();
        Assert.Same(session, desktop.Session);
        second.Dispose();
        Assert.Null(desktop.Session);
        await AgentFixture.EventuallyAsync(() => portal.Calls.Contains("Close session"));
    }

    [Fact]
    public async Task Remembers_the_permission_in_a_file_that_only_the_owner_reads()
    {
        await using FakePortal portal = await FakePortal.StartAsync();
        using (IDisposable use = Desktop(portal).Use())
        {
            Desktop(portal).Open(_ => { }, Limit);
        }

        Assert.Equal("secreto", await File.ReadAllTextAsync(Permission, Limit));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(Permission));

        Desktop(portal).Open(_ => { }, Limit);
        Assert.Contains("SelectDevices secreto", portal.Calls);
    }

    [Fact]
    public async Task Forgets_a_permission_that_only_lets_see()
    {
        await using FakePortal portal = await FakePortal.StartAsync();
        await File.WriteAllTextAsync(Permission, "viejo", Limit);
        portal.AllowsControl = false;

        PortalSession session = Desktop(portal).Open(_ => { }, Limit);

        Assert.False(session.CanControl);
        Assert.False(File.Exists(Permission));
    }

    [Fact]
    public async Task Says_when_the_person_refuses_and_asks_again_next_time()
    {
        await using FakePortal portal = await FakePortal.StartAsync();
        portal.Answer = 1;
        WaylandDesktop desktop = Desktop(portal);

        ScreenUnavailableException error = Assert.Throws<ScreenUnavailableException>(() => desktop.Open(_ => { }, Limit));
        Assert.Equal(ScreenState.Denied, error.State);
        Assert.Null(desktop.Session);

        portal.Answer = 0;
        Assert.NotNull(desktop.Open(_ => { }, Limit));
    }

    [Fact]
    public async Task Says_it_is_waiting_for_the_person_and_takes_the_question_away_when_the_viewer_leaves()
    {
        await using FakePortal portal = await FakePortal.StartAsync();
        portal.Answer = null;
        WaylandDesktop desktop = Desktop(portal);
        IDisposable use = desktop.Use();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Limit);
        var states = new ConcurrentQueue<ScreenState>();

        Task open = Task.Run(() => desktop.Open(states.Enqueue, stop.Token), Limit);
        await AgentFixture.EventuallyAsync(() => !states.IsEmpty);
        Assert.Equal([ScreenState.AskingPermission], states);
        Assert.DoesNotContain("Close request", portal.Calls);

        await stop.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => open);
        use.Dispose();
        await AgentFixture.EventuallyAsync(() => portal.Calls.Contains("Close request"));
    }

    [Fact]
    public async Task Stopping_from_the_desktop_ends_the_session_and_its_memory()
    {
        await using FakePortal portal = await FakePortal.StartAsync();
        WaylandDesktop desktop = Desktop(portal);
        PortalSession session = desktop.Open(_ => { }, Limit);
        Assert.True(File.Exists(Permission));

        portal.Stop();

        await AgentFixture.EventuallyAsync(() => session.Closed.IsCancellationRequested && !File.Exists(Permission));
        Assert.Null(desktop.Session);
    }

    [Fact]
    public async Task Only_shows_when_the_desktop_cannot_be_controlled()
    {
        await using FakePortal portal = await FakePortal.StartAsync();
        (portal.Devices, portal.AllowsControl) = (0, false);
        WaylandDesktop desktop = Desktop(portal);
        using var input = new WaylandInput(desktop, NoKeys, isGnome: false);

        desktop.Open(_ => { }, Limit);

        Assert.Equal(["CreateSession", "SelectSources", "Start"], portal.Calls);
        Assert.Equal("secreto", await File.ReadAllTextAsync(Permission, Limit));
        Assert.Equal(InputState.ViewOnly, input.State);
        input.Press(PointerButton.Left, true);
        await Task.Delay(100, Limit);
        Assert.Equal(3, portal.Calls.Count);
    }

    [Fact]
    public async Task Sends_the_pointer_and_the_keys_in_order()
    {
        await using FakePortal portal = await FakePortal.StartAsync();
        WaylandDesktop desktop = Desktop(portal);
        using var input = new WaylandInput(desktop, NoKeys, isGnome: false);
        input.Press(PointerButton.Left, true); // sin permiso no va a ningún lado
        desktop.Open(_ => { }, Limit);
        portal.Calls.Clear();

        input.Move(new PointerPlace("1", ushort.MaxValue, 0));
        input.Press(PointerButton.Right, true);
        input.Press(PointerButton.Right, false);
        input.Turn(0, PointerWheel.Step);
        input.Turn(PointerWheel.Step / 2, 0);
        input.Turn(PointerWheel.Step / 2, 0);
        input.Press(RemoteKey.ShiftLeft, true);
        input.Press(RemoteKey.ShiftLeft, true);
        input.Press(RemoteKey.ShiftLeft, false);

        await AgentFixture.EventuallyAsync(() => portal.Calls.Count == 7);
        Assert.Equal(
            [
                "NotifyPointerMotionAbsolute 8 499.0 0.0",
                "NotifyPointerButton 111 1",
                "NotifyPointerButton 111 0",
                "NotifyPointerAxisDiscrete 0 -1",
                "NotifyPointerAxisDiscrete 1 1",
                "NotifyKeyboardKeysym FFE1 1",
                "NotifyKeyboardKeysym FFE1 0",
            ],
            portal.Calls);
    }

    [Fact]
    public async Task Lists_a_screen_without_size_until_it_is_seen()
    {
        await using FakePortal portal = await FakePortal.StartAsync();
        WaylandDesktop desktop = Desktop(portal);
        var screens = new WaylandScreens(desktop);
        Assert.Equal([new ScreenInfo("0", "Pantalla 1", 0, 0, true)], screens.List());

        PortalSession session = desktop.Open(_ => { }, Limit);
        session.Saw(7, new ScreenSight(2000, 1600, null));

        Assert.Equal([new ScreenInfo("0", "Pantalla 1", 2000, 1600, true), new ScreenInfo("1", "Pantalla 2", 0, 0, false)], screens.List());
        Assert.Equal(8u, WaylandScreens.Find(session, "1").Node);
        Assert.Equal(7u, WaylandScreens.Find(session, "9").Node);
    }

    [Fact]
    public void Says_it_cannot_without_a_bus()
    {
        var desktop = new WaylandDesktop(Permission, NullLogger.Instance, $"unix:path={_folder.File("nada")}");

        ScreenUnavailableException error = Assert.Throws<ScreenUnavailableException>(() => desktop.Open(_ => { }, Limit));

        Assert.Equal(ScreenState.Failed, error.State);
    }

    private static WaylandKeyboard NoKeys => new(_ => []);

    private WaylandDesktop Desktop(FakePortal portal) => new(Permission, NullLogger.Instance, portal.Address);
}
