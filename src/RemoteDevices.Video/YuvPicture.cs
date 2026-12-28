namespace RemoteDevices.Video;

/// <summary>Fórmula con la que se separaron brillo y color.</summary>
public enum YuvMatrix
{
    Bt601,
    Bt709,
}

/// <summary>Una imagen decodificada: brillo por píxel y color cada 2×2 píxeles.</summary>
/// <param name="FullRange">El brillo va de 0 a 255, en vez de 16 a 235.</param>
public readonly record struct YuvPicture(
    int Width, int Height, YuvPlanes Planes, YuvMatrix Matrix, bool FullRange, TimeSpan Time);

/// <summary>Memoria de los tres planos. Es del decodificador y se reutiliza.</summary>
public readonly unsafe struct YuvPlanes(byte* y, byte* u, byte* v, int yStride, int uStride, int vStride)
    : IEquatable<YuvPlanes>
{
    public byte* Y { get; } = y;

    public byte* U { get; } = u;

    public byte* V { get; } = v;

    public int YStride { get; } = yStride;

    public int UStride { get; } = uStride;

    public int VStride { get; } = vStride;

    public static bool operator ==(YuvPlanes left, YuvPlanes right) => left.Equals(right);

    public static bool operator !=(YuvPlanes left, YuvPlanes right) => !left.Equals(right);

    public bool Equals(YuvPlanes other) => Y == other.Y && U == other.U && V == other.V;

    public override bool Equals(object? obj) => obj is YuvPlanes other && Equals(other);

    public override int GetHashCode() => HashCode.Combine((nint)Y, (nint)U, (nint)V);
}
