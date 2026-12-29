using RemoteDevices.Link.Messages;
using RemoteDevices.Link.Messages.Screen;

namespace RemoteDevices.Link.Tests;

public sealed class ScreenMessageTests
{
    public static TheoryData<string, byte[]> Malformed => new()
    {
        { nameof(ScreenList), [0xFF, 0xFF, 0xFF, 0x7F] },
        { nameof(ScreenList), [1, 0, 0, 0] },
        { nameof(StartScreen), [.. new StartScreen("a", false, 30).Write().ToArray(), 0] },
        { nameof(StartScreen), new StartScreen("a", false, 0).Write().ToArray() },
        { nameof(StartScreen), new StartScreen("a", false, 1000).Write().ToArray() },
        { nameof(ScreenStateChanged), [0] },
        { nameof(ScreenStateChanged), [200] },
        { nameof(ScreenFrame), new ScreenFrame(true, 640, 480, 1).WriteHeader().ToArray() },
        { nameof(ScreenFrame), [.. new ScreenFrame(true, int.MaxValue, 480, 1).WriteHeader().ToArray(), 1] },
        { nameof(ScreenFrameShown), [1, 2, 3] },
        { nameof(CursorShape), new CursorShape(256, 256, 0, 0, new byte[16]).Write().ToArray() },
        { nameof(CursorShape), new CursorShape(2, 2, 2, 0, new byte[16]).Write().ToArray() },
        { nameof(CursorShape), new CursorShape(60000, 60000, 0, 0, new byte[16]).Write().ToArray() },
        { nameof(CursorPosition), new CursorPosition(true, 1, 1, 0, 0).Write().ToArray() },
    };

    [Fact]
    public void Come_back_as_they_were_written()
    {
        var list = new ScreenList([new ScreenInfo(@"\\.\DISPLAY1", "Pantalla 1", 1920, 1080, true), new ScreenInfo("2", "Ñandú", 0, 0, false)]);
        Assert.Equal(list.Screens, ScreenList.Read(Of(list.Write())).Screens);
        Assert.Equal(new StartScreen("x", true, 60), StartScreen.Read(Of(new StartScreen("x", true, 60).Write())));
        Assert.Equal(ScreenState.Protected, ScreenStateChanged.Read(Of(new ScreenStateChanged(ScreenState.Protected).Write())).State);
        Assert.Equal(new ScreenFrameShown(-5), ScreenFrameShown.Read(Of(new ScreenFrameShown(-5).Write())));
        var position = new CursorPosition(false, -40, 7, 800, 600);
        Assert.Equal(position, CursorPosition.Read(Of(position.Write())));

        var frame = new ScreenFrame(true, 1920, 1080, long.MaxValue);
        Assert.Equal(frame, ScreenFrame.Read(Of(new byte[][] { frame.WriteHeader().ToArray(), [7, 8, 9] }.SelectMany(b => b).ToArray()), out var data));
        Assert.Equal([7, 8, 9], data.ToArray());

        CursorShape shape = CursorShape.Read(Of(new CursorShape(1, 2, 0, 1, new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }).Write()));
        Assert.Equal((1, 2, 0, 1), (shape.Width, shape.Height, shape.HotX, shape.HotY));
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8], shape.Pixels.ToArray());
    }

    [Theory]
    [MemberData(nameof(Malformed))]
    public void Reject_what_makes_no_sense(string type, byte[] payload)
    {
        Message message = Of(payload);
        LinkException error = Assert.Throws<LinkException>(() => _ = type switch
        {
            nameof(ScreenList) => ScreenList.Read(message),
            nameof(StartScreen) => StartScreen.Read(message),
            nameof(ScreenStateChanged) => ScreenStateChanged.Read(message),
            nameof(ScreenFrame) => ScreenFrame.Read(message, out _),
            nameof(ScreenFrameShown) => ScreenFrameShown.Read(message),
            nameof(CursorShape) => CursorShape.Read(message),
            _ => (object)CursorPosition.Read(message),
        });
        Assert.Equal(LinkProblem.Protocol, error.Problem);
    }

    private static Message Of(ReadOnlyMemory<byte> payload) => new(MessageType.ScreenList, payload);
}
