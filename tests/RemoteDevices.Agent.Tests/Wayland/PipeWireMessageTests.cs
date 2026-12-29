using RemoteDevices.Agent.Linux.Native;
using RemoteDevices.Agent.Linux.PipeWire;
using RemoteDevices.Link.Messages.Screen;

#pragma warning disable CA1416 // son cuentas: no llaman a nada de Linux

namespace RemoteDevices.Agent.Tests.Wayland;

/// <summary>Lo que se le escribe a PipeWire y lo que se lee de él, sin PipeWire.</summary>
public sealed unsafe class PipeWireMessageTests
{
    [Fact]
    public void Writes_what_the_library_writes()
    {
        // Lo que da spa_pod_builder_add_object, de los encabezados de PipeWire, con estos mismos valores.
        byte[] expected = Convert.FromHexString(
            "500000000F00000003000400030000000100000000000000040000000300000002000000000000000100020000000000"
            + "1C000000130000000300000000000000040000000300000008000000080000000C00000000000000");

        byte[] written = Pod.Object(Pod.FormatObject, Pod.EnumFormat, (1, Pod.Id(2)), (0x20001, Pod.AnyId(8, 12)));

        Assert.Equal(expected, written);
        Assert.Equal(written.Length, Pod.Length(written));
    }

    [Fact]
    public void Finds_a_value_and_the_preferred_of_a_list()
    {
        byte[] pod = Pod.Object(Pod.FormatObject, Pod.Format, (1, Pod.Id(2)), (5, Pod.SizeRange((640, 480), (1, 1), (9, 9))), (7, Pod.Int(3)));

        Assert.Equal(2u, Pod.ReadU32(Pod.Find(pod, 1), 0));
        Assert.Equal(480u, Pod.ReadU32(Pod.Find(pod, 5), 4));
        Assert.Equal(3u, Pod.ReadU32(Pod.Find(pod, 7), 0));
        Assert.True(Pod.Find(pod, 8).IsEmpty);
    }

    [Fact]
    public void Does_not_read_past_the_end_of_a_damaged_message()
    {
        byte[] pod = Pod.Object(Pod.FormatObject, Pod.Format, (1, Pod.Id(2)), (7, Pod.Int(3)));
        for (int length = 0; length < pod.Length; length++)
        {
            Pod.Find(pod.AsSpan(0, length), 7);
        }

        for (int place = 0; place < pod.Length; place++)
        {
            foreach (byte value in (byte[])[0, 0x7F, 0xFF])
            {
                var damaged = (byte[])pod.Clone();
                damaged[place] = value;
                Pod.Find(damaged, 7);
            }
        }
    }

    [Fact]
    public void Reads_the_pointer_and_its_picture()
    {
        byte[] message = Cursor(id: 1, format: 11, width: 2, height: 1, stride: 8);

        fixed (byte* content = message)
        {
            Assert.Equal((30, 40), CursorReading.Read(content, (uint)message.Length, out CursorShape? shape));
            Assert.NotNull(shape);
            Assert.Equal((2, 1, 1, 0), (shape.Width, shape.Height, shape.HotX, shape.HotY));
            Assert.Equal([3, 2, 1, 4, 7, 6, 5, 8], shape.Pixels.ToArray()); // llega RGBA y se guarda BGRA
        }
    }

    [Theory]
    [InlineData(11u, 2, 1, 4)]
    [InlineData(11u, 2, 9, 8)]
    [InlineData(11u, 100000, 100000, 400000)]
    [InlineData(11u, -1, 1, 8)]
    [InlineData(99u, 2, 1, 8)]
    public void Ignores_a_picture_that_does_not_fit(uint format, int width, int height, int stride)
    {
        byte[] message = Cursor(id: 1, format, width, height, stride);

        fixed (byte* content = message)
        {
            Assert.Equal((30, 40), CursorReading.Read(content, (uint)message.Length, out CursorShape? shape));
            Assert.Null(shape);
        }
    }

    [Fact]
    public void Says_when_the_pointer_is_somewhere_else()
    {
        byte[] message = Cursor(id: 0, format: 11, width: 2, height: 1, stride: 8);

        fixed (byte* content = message)
        {
            Assert.Null(CursorReading.Read(content, (uint)message.Length, out _));
            Assert.Null(CursorReading.Read(content, 3, out _));
        }
    }

    private static byte[] Cursor(uint id, uint format, int width, int height, int stride)
    {
        int bitmap = sizeof(PipeWireLibrary.CursorMeta);
        int pixels = bitmap + sizeof(PipeWireLibrary.BitmapMeta);
        var message = new byte[pixels + 8];
        fixed (byte* start = message)
        {
            *(PipeWireLibrary.CursorMeta*)start = new() { Id = id, X = 30, Y = 40, HotX = 1, HotY = 5, BitmapOffset = (uint)bitmap };
            *(PipeWireLibrary.BitmapMeta*)(start + bitmap) = new()
            {
                Format = format, Width = width, Height = height, Stride = stride, Offset = (uint)sizeof(PipeWireLibrary.BitmapMeta),
            };
        }

        ((byte[])[1, 2, 3, 4, 5, 6, 7, 8]).CopyTo(message, pixels);
        return message;
    }
}
