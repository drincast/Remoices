using Avalonia.Input;
using RemoteDevices.Scrcpy.Control;
using RemoteDevices.Viewer.Video;

namespace RemoteDevices.Viewer.Tests;

public sealed class KeyboardInputTests
{
    [Theory]
    [InlineData(Key.Enter, KeyModifiers.None, PhoneKey.Enter, PhoneModifiers.None)]
    [InlineData(Key.Escape, KeyModifiers.None, PhoneKey.Back, PhoneModifiers.None)]
    [InlineData(Key.Left, KeyModifiers.Shift, PhoneKey.Left, PhoneModifiers.Shift)]
    [InlineData(Key.A, KeyModifiers.Control, PhoneKey.A, PhoneModifiers.Ctrl)]
    [InlineData(Key.Z, KeyModifiers.Control | KeyModifiers.Shift, PhoneKey.Z, PhoneModifiers.Ctrl | PhoneModifiers.Shift)]
    public void Translates_the_keys_that_write_nothing(Key key, KeyModifiers held, PhoneKey expected, PhoneModifiers expectedHeld) =>
        Assert.Equal((expected, expectedHeld), KeyboardInput.ToPhone(key, held));

    [Theory]
    [InlineData(Key.A, KeyModifiers.None)] // llega como texto
    [InlineData(Key.E, KeyModifiers.Control | KeyModifiers.Alt)] // AltGr+E escribe €
    [InlineData(Key.F4, KeyModifiers.Alt)]
    [InlineData(Key.Tab, KeyModifiers.Alt)]
    [InlineData(Key.F5, KeyModifiers.None)]
    public void Leaves_the_rest_to_the_computer(Key key, KeyModifiers held) => Assert.Null(KeyboardInput.ToPhone(key, held));
}
