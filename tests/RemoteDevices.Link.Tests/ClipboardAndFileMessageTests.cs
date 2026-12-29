using RemoteDevices.Link.Messages;
using RemoteDevices.Link.Messages.Clipboard;
using RemoteDevices.Link.Messages.Files;

namespace RemoteDevices.Link.Tests;

public sealed class ClipboardAndFileMessageTests
{
    public static TheoryData<string, byte[]> Malformed => new()
    {
        { nameof(ClipboardShare), [2] },
        { nameof(ClipboardShare), [1, 1] },
        { nameof(ClipboardText), new ClipboardText("").Write().ToArray() },
        { nameof(ClipboardText), new ClipboardText("a\0b").Write().ToArray() },
        { nameof(ClipboardText), [2, 0, 0, 0, 0xC3, 0x28] }, // no es UTF-8
        { nameof(ClipboardText), new ClipboardText(new string('a', ClipboardText.MaximumBytes + 1)).Write().ToArray() },
        { nameof(ClipboardStateChanged), [0] },
        { nameof(FileOffer), new FileOffer(0, "a", 1).Write().ToArray() },
        { nameof(FileOffer), new FileOffer(1, "a", -1).Write().ToArray() },
        { nameof(FileOffer), new FileOffer(1, new string('a', FileOffer.MaximumNameBytes + 1), 1).Write().ToArray() },
        { nameof(FileOffer), [.. new FileOffer(1, "a", 1).Write().ToArray(), 0] },
        { nameof(FileChunk), [1, 0, 0, 0] },
        { nameof(FileChunk), [1, 0, 0, 0, .. new byte[FileChunk.MaximumBytes + 1]] },
        { nameof(FileChunk), [0, 0, 0, 0, 1] },
        { nameof(FileCancel), [1, 0, 0] },
        { nameof(FileReceived), new FileReceived(1, -5).Write().ToArray() },
        { nameof(FileSaved), new FileSaved(-1, "a").Write().ToArray() },
        { nameof(FileRefuse), new FileRefuse(1, (FileProblem)9).Write().ToArray() },
    };

    [Fact]
    public void Come_back_as_they_were_written()
    {
        Assert.True(ClipboardShare.Read(Of(new ClipboardShare(true).Write())).IsOn);
        var text = new ClipboardText("áéñ¿€\n\t日本 😀");
        Assert.Equal(text, ClipboardText.Read(Of(text.Write())));
        Assert.Equal(ClipboardState.TooLong, ClipboardStateChanged.Read(Of(new ClipboardStateChanged(ClipboardState.TooLong).Write())).State);
        var offer = new FileOffer(7, "año.txt", 5_000_000_000);
        Assert.Equal(offer, FileOffer.Read(Of(offer.Write())));
        (int id, ReadOnlyMemory<byte> data) = FileChunk.Read(Of((byte[])[.. FileChunk.Header(7).ToArray(), 1, 2, 3]));
        Assert.Equal(7, id);
        Assert.Equal([1, 2, 3], data.ToArray());
        Assert.Equal(new FileCancel(7), FileCancel.Read(Of(new FileCancel(7).Write())));
        Assert.Equal(new FileReceived(7, 0), FileReceived.Read(Of(new FileReceived(7, 0).Write())));
        Assert.Equal(new FileSaved(7, "año (1).txt"), FileSaved.Read(Of(new FileSaved(7, "año (1).txt").Write())));
        Assert.Equal(new FileRefuse(7, FileProblem.NoSpace), FileRefuse.Read(Of(new FileRefuse(7, FileProblem.NoSpace).Write())));
    }

    [Fact]
    public void Copied_text_travels_the_same_from_any_system()
    {
        Assert.Equal("uno\ndos\ntres", ClipboardText.From("uno\r\ndos\ntres")?.Text);
        Assert.Equal("antes", ClipboardText.From("antes\0basura")?.Text);
        Assert.NotNull(ClipboardText.From(new string('a', ClipboardText.MaximumBytes)));
        Assert.Null(ClipboardText.From(new string('ñ', ClipboardText.MaximumBytes)));
    }

    [Fact]
    public void Nothing_private_ends_up_in_a_log_by_mistake()
    {
        Assert.DoesNotContain("secreto", new ClipboardText("secreto").ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("secreto", new FileOffer(1, "secreto", 1).ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("secreto", new FileSaved(1, "secreto").ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Malformed))]
    public void Reject_what_makes_no_sense(string type, byte[] payload)
    {
        Message message = Of(payload);
        LinkException error = Assert.Throws<LinkException>(() => _ = type switch
        {
            nameof(ClipboardShare) => ClipboardShare.Read(message),
            nameof(ClipboardText) => ClipboardText.Read(message),
            nameof(ClipboardStateChanged) => ClipboardStateChanged.Read(message),
            nameof(FileOffer) => FileOffer.Read(message),
            nameof(FileChunk) => FileChunk.Read(message),
            nameof(FileCancel) => FileCancel.Read(message),
            nameof(FileReceived) => FileReceived.Read(message),
            nameof(FileSaved) => FileSaved.Read(message),
            _ => (object)FileRefuse.Read(message),
        });
        Assert.Equal(LinkProblem.Protocol, error.Problem);
    }

    private static Message Of(ReadOnlyMemory<byte> payload) => new(MessageType.FileOffer, payload);
}
