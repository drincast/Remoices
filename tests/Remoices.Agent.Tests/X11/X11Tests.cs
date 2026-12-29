using System.Diagnostics;
using System.Runtime.InteropServices;
using Remoices.Agent.Core.Screen;
using Remoices.Agent.Linux.Input;
using Remoices.Agent.Linux.Screen;
using Remoices.Link.Messages.Input;
using Remoices.Link.Messages.Screen;

#pragma warning disable CA1416 // solo corren con un Xvfb abierto

namespace Remoices.Agent.Tests.X11;

/// <summary>La captura, el ratón y el teclado contra un servidor X de verdad.</summary>
public sealed class X11Tests : IDisposable
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(2);

    private readonly XServer _server = new();
    private readonly string _display;

    public X11Tests()
    {
        Assert.SkipWhen(_server.Name is null, "Falta Xvfb.");
        _display = _server.Name!;
    }

    public void Dispose() => _server.Dispose();

    [Fact]
    public void Lists_the_screen_and_says_when_it_is_missing()
    {
        ScreenInfo screen = Assert.Single(new X11Screens(_display).List());

        Assert.Equal((XServer.Width, XServer.Height, true), (screen.Width, screen.Height, screen.IsPrimary));
        Assert.Throws<ScreenUnavailableException>(() => new X11Screens(":9999").Open("", _ => { }, CancellationToken.None));
        Assert.Throws<InvalidOperationException>(() => new X11Input(":9999"));
    }

    [Fact]
    public void Copies_the_screen_only_when_something_changes()
    {
        using var window = new XWindow(_display);
        window.Paint(0x204060, 0, 0, XServer.Width, XServer.Height);
        using IScreenCapture capture = new X11Screens(_display).Open("no existe", _ => { }, CancellationToken.None);

        Assert.True(capture.TryCapture(Wait, out ScreenPixels pixels));
        Assert.Equal(0x204060, ColorAt(pixels, 639, 479));
        while (capture.TryCapture(TimeSpan.FromMilliseconds(100), out _))
        {
            // Puede quedar un aviso de cuando se abrió la ventana.
        }

        window.Paint(0xFF8000, 600, 400, 10, 10);
        Assert.True(capture.TryCapture(Wait, out pixels));
        Assert.Equal((0xFF8000, 0x204060), (ColorAt(pixels, 605, 405), ColorAt(pixels, 611, 405)));
        Assert.False(capture.TryCapture(TimeSpan.FromMilliseconds(100), out _));
    }

    [Fact]
    public async Task With_two_screens_each_one_has_its_own_picture_and_pointer()
    {
        await _server.SplitAsync(leftWidth: 400);
        using var window = new XWindow(_display);
        window.Paint(0xFF0000, 0, 0, 400, XServer.Height);
        window.Paint(0x0000FF, 400, 0, XServer.Width - 400, XServer.Height);
        var screens = new X11Screens(_display);

        Assert.Equal([("izquierda", 400), ("derecha", 240)], screens.List().Select(screen => (screen.Id, screen.Width)));
        using IScreenCapture left = screens.Open("izquierda", _ => { }, CancellationToken.None);
        using IScreenCapture right = screens.Open("derecha", _ => { }, CancellationToken.None);
        Assert.True(left.TryCapture(Wait, out ScreenPixels pixels));
        Assert.Equal(0xFF0000, ColorAt(pixels, 399, 0));
        Assert.True(right.TryCapture(Wait, out pixels));
        Assert.Equal((240, 0x0000FF), (right.Width, ColorAt(pixels, 0, 0)));

        using var input = new X11Input(_display);
        input.Move(new PointerPlace("derecha", 0, 0));
        input.Press(PointerButton.Left, isDown: true);
        Assert.Equal("+1@400,0", Seen(window));
        left.Cursor!.Read(out CursorPosition outside, out _);
        right.Cursor!.Read(out CursorPosition inside, out _);
        Assert.Equal((false, true, 0), (outside.IsVisible, inside.IsVisible, inside.X));

        await _server.JoinAsync();
        var gone = Assert.Throws<ScreenUnavailableException>(() =>
        {
            for (int turn = 0; turn < 20; turn++)
            {
                right.TryCapture(TimeSpan.FromMilliseconds(100), out ScreenPixels _);
            }
        });
        Assert.Equal(ScreenState.Showing, gone.State);
    }

    [Fact]
    public void Many_captures_leave_nothing_behind()
    {
        var screens = new X11Screens(_display);
        for (int turn = 0; turn < 300; turn++)
        {
            // Un servidor X no acepta más de unas 256 conexiones, así que una que no se cierre se nota.
            using IScreenCapture capture = screens.Open("", _ => { }, CancellationToken.None);
            Assert.True(capture.TryCapture(Wait, out _));
        }
    }

    [Fact]
    public void Follows_the_pointer_and_sends_its_shape_once()
    {
        using IScreenCapture capture = new X11Screens(_display).Open("", _ => { }, CancellationToken.None);
        using var input = new X11Input(_display);
        input.Move(new PointerPlace("", ushort.MaxValue, 0));

        capture.Cursor!.Read(out _, out CursorShape? shape);
        Assert.NotNull(shape);
        Assert.Contains(shape.Pixels.ToArray(), value => value != 0);
        CursorPosition position = default;
        for (int turn = 0; turn < 100 && position.X != XServer.Width - 1; turn++)
        {
            Thread.Sleep(10);
            capture.Cursor.Read(out position, out shape);
        }

        Assert.Null(shape);
        Assert.Equal(new CursorPosition(true, XServer.Width - 1, 0, XServer.Width, XServer.Height), position);
    }

    [Fact]
    public void Clicks_and_turns_the_wheel()
    {
        using var window = new XWindow(_display);
        using var input = new X11Input(_display);

        input.Move(new PointerPlace("", ushort.MaxValue, ushort.MaxValue));
        input.Press(PointerButton.Right, isDown: true);
        input.Press(PointerButton.Right, isDown: false);
        input.Turn(0, 60); // medio paso, como los paneles táctiles
        input.Turn(0, 60);
        input.Turn(-120, -240);

        Assert.Equal(
            "+3@639,479 -3@639,479 +4@639,479 -4@639,479 +5@639,479 -5@639,479 +5@639,479 -5@639,479 +6@639,479 -6@639,479",
            Seen(window));
    }

    [Theory]
    [InlineData("us")]
    [InlineData("es")]
    [InlineData("ru")]
    public async Task Types_the_same_whatever_the_keyboard(string layout)
    {
        await _server.UseLayoutAsync(layout);
        using var window = new XWindow(_display);
        const string Text = "Hola@Ñandú¿€{日😀}";
        string expected = string.Join(' ', Text.EnumerateRunes().Select(rune => $"+{rune} -{rune}"));
        using (var input = new X11Input(_display))
        {
            Assert.Equal(expected, Letters(await SeenWhileAsync(window, () => input.Type(Text))));
        }

        // Al cerrar se quitan las teclas prestadas, y escribir otra vez las vuelve a poner.
        using var again = new X11Input(_display);
        Assert.Equal("+日 -日", Letters(await SeenWhileAsync(window, () => again.Type("日"))));
    }

    [Fact]
    public async Task Every_borrowed_key_is_ready_before_the_first_one_is_pressed()
    {
        // Un programa que apenas empieza a leer el teclado se pierde los cambios de ese momento, y la letra le llega vacía.
        await _server.UseLayoutAsync("us");
        using var window = new XWindow(_display);
        window.ReadKeyboard();
        window.TakeOrder();
        using var input = new X11Input(_display);

        input.Type("añ日b😀");

        Assert.Matches("^M+KKKKK$", window.TakeOrder());
    }

    [Fact]
    public async Task The_keyboard_stays_the_same_for_a_while_after_a_key()
    {
        await _server.UseLayoutAsync("us");
        var input = new X11Input(_display);
        TimeSpan lending = Elapsed(() =>
        {
            input.Type("a");
            input.Type("日");
        });
        TimeSpan closing = Elapsed(() =>
        {
            input.Type("日"); // ya está puesta, así que no espera
            input.Dispose();
        });

        // Son 150 ms, pero el reloj del sistema avanza a saltos.
        Assert.True(lending > TimeSpan.FromMilliseconds(120), $"cambió a los {lending}");
        Assert.True(closing > TimeSpan.FromMilliseconds(120), $"se quitó a los {closing}");
    }

    [Fact]
    public async Task A_borrowed_key_comes_back_after_the_person_changes_the_keyboard()
    {
        await _server.UseLayoutAsync("us");
        using var window = new XWindow(_display);
        using var input = new X11Input(_display);
        Assert.Equal("+😀 -😀", Letters(await SeenWhileAsync(window, () => input.Type("😀"))));

        await _server.UseLayoutAsync("es");

        Assert.Equal("+😀 -😀", Letters(await SeenWhileAsync(window, () => input.Type("😀"))));
    }

    [Fact]
    public async Task Caps_lock_does_not_change_what_is_typed()
    {
        await _server.UseLayoutAsync("es");
        using var window = new XWindow(_display);
        using var input = new X11Input(_display);
        using var x = Remoices.Agent.Linux.Native.XConnection.Open(_display);
        byte caps = Remoices.Agent.Linux.Native.X11.KeysymToKeycode(x.Display, 0xFFE5);
        Remoices.Agent.Linux.Native.XExtensions.TestFakeKey(x.Display, caps, 1, 0);
        Remoices.Agent.Linux.Native.XExtensions.TestFakeKey(x.Display, caps, 0, 0);
        Remoices.Agent.Linux.Native.X11.Sync(x.Display, 0);
        Seen(window);

        input.Type("aBñ1é");

        Assert.Equal("+a -a +B -B +ñ -ñ +1 -1 +é -é", Letters(Seen(window)));
    }

    [Theory]
    [InlineData("us")]
    [InlineData("ru")] // allí no hay ninguna «c» latina
    public async Task Shortcuts_press_the_key_of_the_letter(string layout)
    {
        await _server.UseLayoutAsync(layout);
        using var window = new XWindow(_display);
        using var input = new X11Input(_display);

        input.Press(RemoteKey.ControlLeft, isDown: true);
        input.Press('c', isDown: true);
        input.Press('c', isDown: false);
        input.Press(RemoteKey.ControlLeft, isDown: false);
        input.Press(RemoteKey.F12, isDown: true);
        input.Press(RemoteKey.F12, isDown: false);

        Assert.StartsWith(layout == "us" ? "+FFE3 +c -c -FFE3 +FFC9 -FFC9" : "+FFE3", Seen(window), StringComparison.Ordinal);
    }

    [Fact]
    public void Every_key_is_on_a_normal_keyboard()
    {
        using var window = new XWindow(_display);
        using var input = new X11Input(_display);
        foreach (RemoteKey key in Enum.GetValues<RemoteKey>().Where(key => key != RemoteKey.Character && !key.IsPhoneButton()))
        {
            input.Press(key, isDown: true);
            input.Press(key, isDown: false);
            string seen = Seen(window);
            Assert.True(seen.StartsWith('+'), $"{key}: {seen}");
        }
    }

    private static TimeSpan Elapsed(Action act)
    {
        long start = Stopwatch.GetTimestamp();
        act();
        return Stopwatch.GetElapsedTime(start);
    }

    private static int ColorAt(ScreenPixels pixels, int x, int y) =>
        Marshal.ReadInt32(pixels.Address + (y * pixels.Stride) + (x * 4)) & 0xFFFFFF;

    /// <summary>Sin las teclas que solo se mantienen.</summary>
    private static string Letters(string seen) =>
        string.Join(' ', seen.Split(' ').Where(part => !part[1..].StartsWith("FE0", StringComparison.Ordinal) && !part[1..].StartsWith("FFE", StringComparison.Ordinal)));

    /// <summary>Lee mientras se escribe, como cualquier programa: una tecla prestada solo vale un momento.</summary>
    private static async Task<string> SeenWhileAsync(XWindow window, Action act)
    {
        var seen = new List<string>();
        Task acting = Task.Run(act);
        while (!acting.IsCompleted)
        {
            seen.Add(window.Take());
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }

        await acting;
        seen.Add(Seen(window));
        return string.Join(' ', seen.Where(part => part.Length > 0));
    }

    private static string Seen(XWindow window)
    {
        Thread.Sleep(100);
        return window.Take();
    }
}
