using System.Runtime.CompilerServices;
using RemoteDevices.Agent.Windows.Input;
using RemoteDevices.Agent.Windows.Native;
using RemoteDevices.Link.Messages.Input;

#pragma warning disable CA1416 // son cuentas y tamaños: no llaman a Windows

namespace RemoteDevices.Agent.Tests;

/// <summary>Lo del ratón y el teclado de Windows que se puede comprobar sin Windows.</summary>
public sealed class WindowsInputTests
{
    [Theory]
    [InlineData(1920)]
    [InlineData(1366)]
    [InlineData(7680)]
    public void Every_pixel_comes_back_the_same(int size)
    {
        for (int pixel = 0; pixel < size; pixel++)
        {
            // Lo que hace Windows con la coordenada.
            Assert.Equal(pixel, (int)((long)WindowsInput.ToDesktop(pixel, size) * size / 65536));
        }
    }

    [Fact]
    public void Every_key_has_its_own_code()
    {
        IEnumerable<RemoteKey> keys = Enum.GetValues<RemoteKey>().Where(key => key != RemoteKey.Character && !key.IsPhoneButton());
        var codes = keys.Select(VirtualKey.Of).ToList();

        Assert.Equal(codes.Count, codes.Distinct().Count());
        Assert.Equal(new VirtualKey(0x7B, false), VirtualKey.Of(RemoteKey.F12));
    }

    [Theory]
    [InlineData('c', 0x0043, 0x43, false)]
    [InlineData('A', 0x0141, 0x41, true)]
    [InlineData('@', 0x0632, null, false)] // pide AltGr
    [InlineData('c', -1, 0x43, false)] // un teclado sin letras latinas
    [InlineData('ñ', -1, null, false)]
    public void Finds_the_key_of_a_sign(char character, short scan, int? key, bool shift)
    {
        Assert.Equal((ushort?)key, VirtualKey.Of(character, scan, out bool needsShift));
        Assert.Equal(shift, needsShift);
    }

    [Fact]
    public void Events_have_the_size_windows_expects() => Assert.Equal(40, Unsafe.SizeOf<InputEvent>());

    [Fact]
    public void Accents_go_as_text_down_and_up()
    {
        var events = new List<InputEvent>();
        WindowsInput.AddTyped(events, '€', 0, capitals: false);

        Assert.Equal(
            [('€', KeyboardEvent.Unicode), ('€', KeyboardEvent.Unicode | KeyboardEvent.Up)],
            events.Select(e => ((char)e.Key.ScanCode, e.Key.Flags)));
    }
}
