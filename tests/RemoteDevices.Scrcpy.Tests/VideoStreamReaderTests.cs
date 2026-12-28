using System.Buffers.Binary;
using RemoteDevices.Core.Media;

namespace RemoteDevices.Scrcpy.Tests;

public sealed class VideoStreamReaderTests
{
    private const ulong Size = 1UL << 63;
    private const ulong Config = 1UL << 62;
    private const ulong Key = 1UL << 61;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Reads_time_and_key_frames()
    {
        VideoStreamReader reader = Read(Packet(Key | 1000, 1, 2), Packet(17_000, 3));

        (byte[] first, VideoPacket key) = await NextAsync(reader);
        (byte[] second, VideoPacket normal) = await NextAsync(reader);

        Assert.Equal([1, 2], first);
        Assert.True(key.IsKeyFrame);
        Assert.Equal(TimeSpan.FromMilliseconds(1), key.Time);
        Assert.Equal([3], second);
        Assert.False(normal.IsKeyFrame);
        Assert.Equal(TimeSpan.FromMilliseconds(17), normal.Time);
        Assert.Null(await reader.ReadAsync(Cancellation));
    }

    [Fact]
    public async Task Joins_the_configuration_with_the_next_frame()
    {
        VideoStreamReader reader = Read(Header(Size, 0), Packet(Config, 7, 8), Packet(Key, 5), Packet(1, 1));

        Assert.Equal([7, 8, 5], (await NextAsync(reader)).Data);
        Assert.Equal([1], (await NextAsync(reader)).Data);
    }

    [Fact]
    public async Task Forgets_a_configuration_replaced_by_a_rotation()
    {
        VideoStreamReader reader = Read(Packet(Config, 7), Header(Size, 0), Packet(Config, 8), Packet(Key, 5));

        Assert.Equal([8, 5], (await NextAsync(reader)).Data);
    }

    [Fact]
    public async Task Reads_packets_larger_than_the_first_buffer()
    {
        byte[] large = new byte[700_000];
        Random.Shared.NextBytes(large);
        VideoStreamReader reader = Read(Packet(Config, 9), Packet(Key, large));

        Assert.Equal([9, .. large], (await NextAsync(reader)).Data);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(13)]
    public async Task Ends_when_the_connection_is_cut_in_the_middle_of_a_packet(int length)
    {
        VideoStreamReader reader = Read(Packet(0, 1, 2, 3)[..length]);

        Assert.Null(await reader.ReadAsync(Cancellation));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(65 * 1024 * 1024)]
    public async Task Rejects_an_impossible_size(int size)
    {
        VideoStreamReader reader = Read(Header(0, size));

        await Assert.ThrowsAsync<InvalidDataException>(() => reader.ReadAsync(Cancellation).AsTask());
    }

    private static VideoStreamReader Read(params byte[][] parts) => new(new MemoryStream([.. parts.SelectMany(p => p)]));

    // El búfer se reutiliza, así que se copia antes de leer el siguiente.
    private static async Task<(byte[] Data, VideoPacket Packet)> NextAsync(VideoStreamReader reader)
    {
        VideoPacket packet = (await reader.ReadAsync(Cancellation))!.Value;
        return (packet.Data.ToArray(), packet);
    }

    private static byte[] Packet(ulong flags, params byte[] data) => [.. Header(flags, data.Length), .. data];

    private static byte[] Header(ulong flags, int size)
    {
        byte[] header = new byte[12];
        BinaryPrimitives.WriteUInt64BigEndian(header, flags);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(8), size);
        return header;
    }
}
