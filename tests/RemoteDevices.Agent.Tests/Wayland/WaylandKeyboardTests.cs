using System.Text;
using RemoteDevices.Agent.Linux.Input;
using RemoteDevices.Link.Messages.Input;

#pragma warning disable CA1416 // solo le pide nombres a GTK, y sin GTK se omiten

namespace RemoteDevices.Agent.Tests.Wayland;

public sealed class WaylandKeyboardTests
{
    private const uint Acute = 0xFE51;

    [Fact]
    public void A_sign_with_its_own_key_is_one_press()
    {
        SkipWithoutGtk();
        var keyboard = new WaylandKeyboard(Keys(('a', new KeyPlace(30, 0, 0)), ('A', new KeyPlace(30, 0, 1))));

        Assert.Equal([new WaylandKey('a')], keyboard.Find(new Rune('a')));
        Assert.Equal([new WaylandKey('A')], keyboard.Find(new Rune('A')));
    }

    [Fact]
    public void An_accented_letter_without_a_key_is_the_accent_and_the_letter()
    {
        SkipWithoutGtk();
        var keyboard = new WaylandKeyboard(Keys(('e', new KeyPlace(18, 0, 0)), (Acute, new KeyPlace(40, 0, 0))));

        Assert.Equal([new WaylandKey(Acute), new WaylandKey('e')], keyboard.Find(new Rune('é')));
        Assert.Empty(keyboard.Find(new Rune('É')));
        Assert.Empty(keyboard.Find(new Rune('è')));
        Assert.Empty(keyboard.Find(new Rune('日')));
    }

    [Fact]
    public void Says_the_exact_key_when_the_desktop_would_choose_a_wrong_one()
    {
        SkipWithoutGtk();
        var easy = new KeyPlace(13, 0, 1);
        var keyboard = new WaylandKeyboard(Keys(('?', new KeyPlace(12, 0, 3)), ('?', easy), ('?', new KeyPlace(53, 1, 0))));

        Assert.Equal([new WaylandKey('?', easy)], keyboard.Find(new Rune('?')));
    }

    [Fact]
    public void A_wheel_turns_when_the_parts_complete_a_step()
    {
        var wheel = default(WheelSteps);

        Assert.Equal(0, wheel.Add(PointerWheel.Step - 1));
        Assert.Equal(1, wheel.Add(1));
        Assert.Equal(-2, wheel.Add((-2 * PointerWheel.Step) - 5));
        Assert.Equal(0, wheel.Add(5));
        Assert.Equal(1, wheel.Add(PointerWheel.Step));
    }

    private static Func<uint, IReadOnlyList<KeyPlace>> Keys(params (uint Keysym, KeyPlace Place)[] keys) =>
        keysym => [.. keys.Where(key => key.Keysym == keysym).Select(key => key.Place)];

    /// <summary>GTK da el número de cada signo.</summary>
    private static void SkipWithoutGtk()
    {
        try
        {
            Keysyms.Of(new Rune('a'));
        }
        catch (DllNotFoundException)
        {
            Assert.Skip("Falta GTK.");
        }
    }
}
