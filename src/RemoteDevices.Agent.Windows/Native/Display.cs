using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RemoteDevices.Agent.Windows.Native;

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct MonitorInfo
{
    public const uint Primary = 1;

    public uint Size;
    public Rect Area;
    public Rect WorkArea;
    public uint Flags;
    public fixed char Device[32];
}

[StructLayout(LayoutKind.Sequential)]
internal struct CursorInfo
{
    public const uint Showing = 1;

    public uint Size;
    public uint Flags;
    public nint Cursor;
    public int X;
    public int Y;
}

[StructLayout(LayoutKind.Sequential)]
internal struct IconInfo
{
    public int IsIcon;
    public int HotX;
    public int HotY;
    public nint Mask;
    public nint Color;
}

[StructLayout(LayoutKind.Sequential)]
internal struct BitmapInfo
{
    public uint Size;
    public int Width;
    public int Height;
    public ushort Planes;
    public ushort BitCount;
    public uint Compression;
    public uint ImageSize;
    public int XPixelsPerMeter;
    public int YPixelsPerMeter;
    public uint ColorsUsed;
    public uint ColorsImportant;

    /// <summary>Cuatro bytes por píxel y la primera fila arriba, que en Windows se pide con el alto negativo.</summary>
    public static BitmapInfo Bgra(int width, int height) => new()
    {
        Size = (uint)Unsafe.SizeOf<BitmapInfo>(),
        Width = width,
        Height = -height,
        Planes = 1,
        BitCount = 32,
    };
}

[StructLayout(LayoutKind.Sequential)]
internal struct Bitmap
{
    public int Type;
    public int Width;
    public int Height;
    public int WidthBytes;
    public ushort Planes;
    public ushort BitsPixel;
    public nint Bits;
}

/// <summary>Funciones de Windows para leer la pantalla y el puntero. Los nombres son los del sistema.</summary>
internal static unsafe partial class Display
{
    public const uint DesktopReadObjects = 0x0001;
    public const uint SourceCopy = 0x00CC0020;

    [LibraryImport("user32")]
    public static partial int EnumDisplayMonitors(
        nint context, nint clip, delegate* unmanaged<nint, nint, Rect*, nint, int> callback, nint data);

    [LibraryImport("user32", EntryPoint = "GetMonitorInfoW")]
    public static partial int GetMonitorInfo(nint monitor, ref MonitorInfo info);

    [LibraryImport("user32", SetLastError = true)]
    public static partial nint OpenInputDesktop(uint flags, int inherit, uint access);

    [LibraryImport("user32")]
    public static partial int CloseDesktop(nint desktop);

    [LibraryImport("user32")]
    public static partial int GetCursorInfo(ref CursorInfo info);

    [LibraryImport("user32")]
    public static partial int GetIconInfo(nint icon, out IconInfo info);

    [LibraryImport("user32")]
    public static partial nint GetDC(nint window);

    [LibraryImport("user32")]
    public static partial int ReleaseDC(nint window, nint context);

    [LibraryImport("gdi32")]
    public static partial nint CreateCompatibleDC(nint context);

    [LibraryImport("gdi32")]
    public static partial int DeleteDC(nint context);

    [LibraryImport("gdi32")]
    public static partial nint CreateDIBSection(nint context, in BitmapInfo info, uint usage, out nint bits, nint section, uint offset);

    [LibraryImport("gdi32")]
    public static partial nint SelectObject(nint context, nint handle);

    [LibraryImport("gdi32", SetLastError = true)]
    public static partial int BitBlt(
        nint target, int x, int y, int width, int height, nint source, int sourceX, int sourceY, uint operation);

    [LibraryImport("gdi32")]
    public static partial int GdiFlush();

    [LibraryImport("gdi32", EntryPoint = "GetObjectW")]
    public static partial int GetObject(nint handle, int size, out Bitmap bitmap);

    [LibraryImport("gdi32")]
    public static partial int GetDIBits(nint context, nint bitmap, uint start, uint lines, byte* bits, ref BitmapInfo info, uint usage);
}
