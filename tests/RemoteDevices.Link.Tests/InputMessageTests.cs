using System.Text;
using RemoteDevices.Link.Messages;
using RemoteDevices.Link.Messages.Input;

namespace RemoteDevices.Link.Tests;

public sealed class InputMessageTests
{
    private static readonly PointerPlace Place = new("1", 100, 65535);

    public static TheoryData<string, byte[]> Malformed => new()
    {
        { nameof(PointerMove), [] },
        { nameof(PointerMove), new PointerMove(Place, (HeldKeys)0x10).Write().ToArray() },
        { nameof(PointerMove), [.. new PointerMove(Place, HeldKeys.None).Write().ToArray(), 0] },
        { nameof(PointerMove), new PointerMove(new PointerPlace(new string('x', 5000), 0, 0), HeldKeys.None).Write().ToArray() },
        { nameof(PointerButtonChange), new PointerButtonChange(Place, 0, true, HeldKeys.None).Write().ToArray() },
        { nameof(PointerButtonChange), new PointerButtonChange(Place, (PointerButton)6, true, HeldKeys.None).Write().ToArray() },
        { nameof(PointerWheel), new PointerWheel(Place, 0, PointerWheel.Maximum + 1, HeldKeys.None).Write().ToArray() },
        { nameof(PointerWheel), new PointerWheel(Place, int.MinValue, 0, HeldKeys.None).Write().ToArray() },
        { nameof(KeyChange), new KeyChange((RemoteKey)200, default, true, HeldKeys.None).Write().ToArray() },
        { nameof(KeyChange), new KeyChange(RemoteKey.Enter, 'x', true, HeldKeys.None).Write().ToArray() },
        { nameof(KeyChange), new KeyChange(RemoteKey.Character, default, true, HeldKeys.None).Write().ToArray() },
        { nameof(KeyChange), new KeyChange(RemoteKey.Character, '\uD83D', true, HeldKeys.None).Write().ToArray() },
        { nameof(TypedText), new TypedText("uno\ndos").Write().ToArray() },
        { nameof(TypedText), new TypedText("\u001b[2J").Write().ToArray() },
        { nameof(TypedText), new TypedText(new string('a', TypedText.MaximumBytes + 1)).Write().ToArray() },
        { nameof(TypedText), [2, 0, 0, 0, 0xC3, 0x28] }, // no es UTF-8
        { nameof(InputStateChanged), [0] },
        { nameof(InputStateChanged), [9] },
    };

    [Fact]
    public void Come_back_as_they_were_written()
    {
        var move = new PointerMove(Place, HeldKeys.All);
        Assert.Equal(move, PointerMove.Read(Of(move.Write())));
        var button = new PointerButtonChange(Place, PointerButton.Forward, true, HeldKeys.Shift);
        Assert.Equal(button, PointerButtonChange.Read(Of(button.Write())));
        var wheel = new PointerWheel(Place, -PointerWheel.Maximum, 30, HeldKeys.Control);
        Assert.Equal(wheel, PointerWheel.Read(Of(wheel.Write())));
        var key = new KeyChange(RemoteKey.Character, 'ñ', false, HeldKeys.Control | HeldKeys.Alt);
        Assert.Equal(key, KeyChange.Read(Of(key.Write())));
        var text = new TypedText("áéñ¿€ 日本 😀");
        Assert.Equal(text, TypedText.Read(Of(text.Write())));
        Assert.Equal(InputState.Elevated, InputStateChanged.Read(Of(new InputStateChanged(InputState.Elevated).Write())).State);
        Assert.Equal(TypedText.MaximumBytes, Encoding.UTF8.GetByteCount(TypedText.Read(Of(new TypedText(new('a', 1024)).Write())).Text));
    }

    [Theory]
    [MemberData(nameof(Malformed))]
    public void Reject_what_makes_no_sense(string type, byte[] payload)
    {
        Message message = Of(payload);
        LinkException error = Assert.Throws<LinkException>(() => _ = type switch
        {
            nameof(PointerMove) => PointerMove.Read(message),
            nameof(PointerButtonChange) => PointerButtonChange.Read(message),
            nameof(PointerWheel) => PointerWheel.Read(message),
            nameof(KeyChange) => KeyChange.Read(message),
            nameof(TypedText) => TypedText.Read(message),
            _ => (object)InputStateChanged.Read(message),
        });
        Assert.Equal(LinkProblem.Protocol, error.Problem);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(32768, 960)]
    [InlineData(65535, 1919)]
    public void A_place_falls_inside_the_screen(ushort part, int pixel) =>
        Assert.Equal((pixel, 0), new PointerPlace("1", part, 0).In(1920, 1080));

    private static Message Of(ReadOnlyMemory<byte> payload) => new(MessageType.Key, payload);
}
