using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using RemoteDevices.ScreenEncoding.Native;

namespace RemoteDevices.ScreenEncoding.Tests;

/// <summary>
/// Las estructuras tienen que ocupar lo mismo que en C, o la librería leería basura. Los números salen de compilar las
/// cabeceras de OpenH264 2.6.0 con GCC para Linux y para Windows: son iguales.
/// </summary>
public sealed class OpenH264LayoutTests
{
    [Fact]
    public void Sizes_match_the_c_headers()
    {
        Assert.Equal(924, Unsafe.SizeOf<EncoderParameters>());
        Assert.Equal(200, Unsafe.SizeOf<SpatialLayer>());
        Assert.Equal(152, Unsafe.SizeOf<SliceArgument>());
        Assert.Equal(56, Unsafe.SizeOf<LayerOutput>());
        Assert.Equal(7192, Unsafe.SizeOf<FrameOutput>());
        Assert.Equal(80, Unsafe.SizeOf<SourcePicture>());
    }

    [Theory]
    [InlineData(typeof(EncoderParameters), nameof(EncoderParameters.Layers), 32)]
    [InlineData(typeof(EncoderParameters), nameof(EncoderParameters.Complexity), 832)]
    [InlineData(typeof(EncoderParameters), nameof(EncoderParameters.IntraPeriod), 836)]
    [InlineData(typeof(EncoderParameters), nameof(EncoderParameters.Threads), 892)]
    [InlineData(typeof(EncoderParameters), nameof(EncoderParameters.SceneChangeDetect), 912)]
    [InlineData(typeof(SpatialLayer), nameof(SpatialLayer.Qp), 28)]
    [InlineData(typeof(SpatialLayer), nameof(SpatialLayer.Slices), 32)]
    [InlineData(typeof(LayerOutput), nameof(LayerOutput.NalCount), 16)]
    [InlineData(typeof(LayerOutput), nameof(LayerOutput.Data), 32)]
    [InlineData(typeof(FrameOutput), nameof(FrameOutput.FrameType), 7176)]
    [InlineData(typeof(FrameOutput), nameof(FrameOutput.Size), 7180)]
    [InlineData(typeof(SourcePicture), nameof(SourcePicture.Y), 24)]
    [InlineData(typeof(SourcePicture), nameof(SourcePicture.Time), 64)]
    public void Fields_are_where_c_puts_them(Type type, string field, int offset) =>
        Assert.Equal(offset, (int)Marshal.OffsetOf(type, field));
}
