using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RemoteDevices.ScreenEncoding.Native;

// Estructuras de codec_app_def.h, de OpenH264 2.6. Van campo por campo en el mismo orden que allí. Una prueba compara sus
// tamaños con los que da el compilador de C.

[InlineArray(35)]
internal struct SliceSizes
{
    private uint _first;
}

[StructLayout(LayoutKind.Sequential)]
internal struct SliceArgument
{
    public int Mode;
    public uint Count;
    public SliceSizes Sizes;
    public uint SizeLimit;
}

[StructLayout(LayoutKind.Sequential)]
internal struct SpatialLayer
{
    public int Width;
    public int Height;
    public float FrameRate;
    public int Bitrate;
    public int MaximumBitrate;
    public int Profile;
    public int Level;
    public int Qp;
    public SliceArgument Slices;
    public byte DescribesSignal;
    public byte VideoFormat;
    public byte FullRange;
    public byte DescribesColor;
    public byte Primaries;
    public byte Transfer;
    public byte Matrix;
    public byte DescribesAspect;
    public int Aspect;
    public ushort AspectWidth;
    public ushort AspectHeight;
}

[InlineArray(4)]
internal struct SpatialLayers
{
    private SpatialLayer _first;
}

[StructLayout(LayoutKind.Sequential)]
internal struct EncoderParameters
{
    public int Usage;
    public int Width;
    public int Height;
    public int Bitrate;
    public int RateControl;
    public float FrameRate;
    public int TemporalLayers;
    public int SpatialLayerCount;
    public SpatialLayers Layers;
    public int Complexity;
    public uint IntraPeriod;
    public int ReferenceFrames;
    public int ParameterSetStrategy;
    public byte PrefixNal;
    public byte Ssei;
    public byte Simulcast;
    public int Padding;
    public int Cabac;
    public byte FrameSkip;
    public int MaximumBitrate;
    public int MaximumQp;
    public int MinimumQp;
    public uint MaximumNalSize;
    public byte LongTermReference;
    public int LongTermReferences;
    public uint LongTermPeriod;
    public ushort Threads;
    public byte LoadBalancing;
    public int LoopFilterDisable;
    public int LoopFilterAlpha;
    public int LoopFilterBeta;
    public byte Denoise;
    public byte BackgroundDetection;
    public byte AdaptiveQuant;
    public byte FrameCropping;
    public byte SceneChangeDetect;
    public byte LosslessLink;
    public byte FixOvershoot;
    public int IdrBitrateRatio;
    public byte PsnrY;
    public byte PsnrU;
    public byte PsnrV;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct LayerOutput
{
    public byte TemporalId;
    public byte SpatialId;
    public byte QualityId;
    public int FrameType;
    public byte LayerType;
    public int SubSequence;
    public int NalCount;
    public int* NalLengths;
    public byte* Data;
    public fixed float Psnr[3];
}

[InlineArray(128)]
internal struct LayerOutputs
{
    private LayerOutput _first;
}

[StructLayout(LayoutKind.Sequential)]
internal struct FrameOutput
{
    public int LayerCount;
    public LayerOutputs Layers;
    public int FrameType;
    public int Size;
    public long Time;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct SourcePicture
{
    public int ColorFormat;
    public fixed int Strides[4];
    public byte* Y;
    public byte* U;
    public byte* V;
    public byte* Unused;
    public int Width;
    public int Height;
    public long Time;
    public byte PsnrY;
    public byte PsnrU;
    public byte PsnrV;
}
