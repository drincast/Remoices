using System.Runtime.InteropServices;

namespace RemoteDevices.Agent.Linux.Native;

/// <summary>Extensiones de X11: memoria compartida, avisos de cambios, puntero, pantallas y ratón y teclado simulados.</summary>
internal static unsafe partial class XExtensions
{
    /// <summary>Avisa cada vez que crece la zona cambiada.</summary>
    public const int DamageReportBoundingBox = 2;

    public const int ScreenChangeMask = 1;
    public const nuint DisplayCursorMask = 1;

    private const string Shared = "libXext.so.6";
    private const string Damage = "libXdamage.so.1";
    private const string Fixes = "libXfixes.so.3";
    private const string RandR = "libXrandr.so.2";
    private const string Test = "libXtst.so.6";

    [LibraryImport(Shared, EntryPoint = "XShmQueryExtension")]
    public static partial int ShmQueryExtension(nint display);

    [LibraryImport(Shared, EntryPoint = "XShmCreateImage")]
    public static partial X11.Image* ShmCreateImage(
        nint display, nint visual, uint depth, int format, nint data, SharedSegment* segment, uint width, uint height);

    [LibraryImport(Shared, EntryPoint = "XShmAttach")]
    public static partial int ShmAttach(nint display, SharedSegment* segment);

    [LibraryImport(Shared, EntryPoint = "XShmDetach")]
    public static partial int ShmDetach(nint display, SharedSegment* segment);

    [LibraryImport(Shared, EntryPoint = "XShmGetImage")]
    public static partial int ShmGetImage(nint display, nuint window, X11.Image* image, int x, int y, nuint planes);

    [LibraryImport(Damage, EntryPoint = "XDamageQueryExtension")]
    public static partial int DamageQueryExtension(nint display, out int firstEvent, out int firstError);

    [LibraryImport(Damage, EntryPoint = "XDamageCreate")]
    public static partial nuint DamageCreate(nint display, nuint window, int level);

    [LibraryImport(Damage, EntryPoint = "XDamageDestroy")]
    public static partial void DamageDestroy(nint display, nuint damage);

    [LibraryImport(Damage, EntryPoint = "XDamageSubtract")]
    public static partial void DamageSubtract(nint display, nuint damage, nuint repair, nuint parts);

    [LibraryImport(Fixes, EntryPoint = "XFixesQueryExtension")]
    public static partial int FixesQueryExtension(nint display, out int firstEvent, out int firstError);

    [LibraryImport(Fixes, EntryPoint = "XFixesSelectCursorInput")]
    public static partial void FixesSelectCursorInput(nint display, nuint window, nuint mask);

    [LibraryImport(Fixes, EntryPoint = "XFixesGetCursorImage")]
    public static partial CursorImage* FixesGetCursorImage(nint display);

    [LibraryImport(Fixes, EntryPoint = "XFixesSelectSelectionInput")]
    public static partial void FixesSelectSelectionInput(nint display, nuint window, nuint selection, nuint mask);

    [LibraryImport(RandR, EntryPoint = "XRRQueryExtension")]
    public static partial int RandRQueryExtension(nint display, out int firstEvent, out int firstError);

    [LibraryImport(RandR, EntryPoint = "XRRSelectInput")]
    public static partial void RandRSelectInput(nint display, nuint window, int mask);

    [LibraryImport(RandR, EntryPoint = "XRRUpdateConfiguration")]
    public static partial int RandRUpdateConfiguration(X11.Event* change);

    [LibraryImport(RandR, EntryPoint = "XRRGetMonitors")]
    public static partial MonitorInfo* RandRGetMonitors(nint display, nuint window, int active, out int count);

    [LibraryImport(RandR, EntryPoint = "XRRFreeMonitors")]
    public static partial void RandRFreeMonitors(MonitorInfo* monitors);

    [LibraryImport(Test, EntryPoint = "XTestQueryExtension")]
    public static partial int TestQueryExtension(nint display, out int firstEvent, out int firstError, out int major, out int minor);

    [LibraryImport(Test, EntryPoint = "XTestFakeMotionEvent")]
    public static partial int TestFakeMotion(nint display, int screen, int x, int y, nuint delay);

    [LibraryImport(Test, EntryPoint = "XTestFakeButtonEvent")]
    public static partial int TestFakeButton(nint display, uint button, int isDown, nuint delay);

    [LibraryImport(Test, EntryPoint = "XTestFakeKeyEvent")]
    public static partial int TestFakeKey(nint display, uint keycode, int isDown, nuint delay);

    [StructLayout(LayoutKind.Sequential)]
    public struct SharedSegment
    {
        public nuint Segment;
        public int Id;
        public nint Address;
        public int ReadOnly;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct CursorImage
    {
        public short X;
        public short Y;
        public ushort Width;
        public ushort Height;
        public ushort HotX;
        public ushort HotY;
        public nuint Serial;

        /// <summary>Un color por cada 8 bytes, con la transparencia ya aplicada.</summary>
        public nuint* Pixels;
        public nuint Atom;
        public nint Name;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MonitorInfo
    {
        public nuint Name;
        public int IsPrimary;
        public int IsAutomatic;
        public int Outputs;
        public int X;
        public int Y;
        public int Width;
        public int Height;
        public int MillimetersWidth;
        public int MillimetersHeight;
        public nint OutputList;
    }
}
