using RemoteDevices.Link.Messages;

namespace RemoteDevices.Link.Tests;

public sealed class PayloadTests
{
    [Fact]
    public void Reads_what_was_written()
    {
        ReadOnlyMemory<byte> written = new PayloadWriter()
            .Byte(7).Flag(true).U16(65000).I32(-5).I64(long.MaxValue).Text("ñandú 🙂").Bytes([1, 2]).Raw([3, 4, 5]).Written;

        var reader = new PayloadReader(written.Span);

        Assert.Equal(7, reader.Byte());
        Assert.True(reader.Flag());
        Assert.Equal(65000, reader.U16());
        Assert.Equal(-5, reader.I32());
        Assert.Equal(long.MaxValue, reader.I64());
        Assert.Equal("ñandú 🙂", reader.Text(64));
        Assert.Equal([1, 2], reader.Bytes(2).ToArray());
        Assert.Equal([3, 4, 5], reader.Rest().ToArray());
        reader.End();
    }

    [Fact]
    public void Rejects_what_does_not_fit()
    {
        AssertMalformed(static () => new PayloadReader([1]).U16());
        AssertMalformed(static () => new PayloadReader([2]).Flag());
        AssertMalformed(static () => new PayloadReader([9]).Enum<HelloIntent>());
        AssertMalformed(static () => new PayloadReader([5, 0, 0, 0, 1]).Bytes(100));
        AssertMalformed(static () => new PayloadReader([5, 0, 0, 0, 1, 2, 3, 4, 5]).Bytes(4));
        AssertMalformed(static () => new PayloadReader([255, 255, 255, 255, 1]).Bytes(100));
        AssertMalformed(static () => new PayloadReader([1, 0, 0, 0, 0xFF]).Text(10));
        AssertMalformed(static () => new PayloadReader([10, 0, 0, 0]).I32(0, 9));
        AssertMalformed(static () => new PayloadReader([1]).End());
    }

    [Fact]
    public void Another_version_is_told_apart_from_garbage()
    {
        var future = new Message(MessageType.Hello, new PayloadWriter().U16(99).Raw([1, 2, 3]).Written);

        Assert.Equal(LinkProblem.Version, Assert.Throws<LinkException>(() => Hello.Read(future)).Problem);
    }

    private static void AssertMalformed(Action read) =>
        Assert.Equal(LinkProblem.Protocol, Assert.Throws<LinkException>(read).Problem);
}
