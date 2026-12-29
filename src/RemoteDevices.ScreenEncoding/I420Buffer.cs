using System.Runtime.InteropServices;

namespace RemoteDevices.ScreenEncoding;

/// <summary>Memoria para una imagen en el formato que piden los compresores: brillo completo y color a la mitad.</summary>
public sealed unsafe class I420Buffer : IDisposable
{
    private const int Alignment = 64;

    private byte* _memory;

    /// <param name="width">Ancho. Debe ser par.</param>
    /// <param name="height">Alto. Debe ser par.</param>
    public I420Buffer(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        ArgumentOutOfRangeException.ThrowIfNotEqual((width | height) & 1, 0, nameof(width));
        (Width, Height) = (width, height);
        YStride = (width + Alignment - 1) & -Alignment;
        ChromaStride = ((width / 2) + Alignment - 1) & -Alignment;
        nuint size = ((nuint)YStride * (nuint)height) + ((nuint)ChromaStride * (nuint)height);
        _memory = (byte*)NativeMemory.AlignedAlloc(size, Alignment);
    }

    public int Width { get; }

    public int Height { get; }

    public int YStride { get; }

    public int ChromaStride { get; }

    internal byte* Y => _memory;

    internal byte* U => _memory + ((nint)YStride * Height);

    internal byte* V => U + ((nint)ChromaStride * (Height / 2));

    public void Dispose()
    {
        NativeMemory.AlignedFree(_memory);
        _memory = null;
    }
}
