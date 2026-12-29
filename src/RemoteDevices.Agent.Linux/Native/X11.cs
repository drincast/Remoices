using System.Runtime.InteropServices;

namespace RemoteDevices.Agent.Linux.Native;

/// <summary>Lo básico de X11: conexión, eventos, puntero y teclado. Los nombres son los del sistema.</summary>
/// <remarks>Los tipos «long» de C ocupan 8 bytes en los Linux de 64 bits, que son los únicos que se admiten.</remarks>
internal static unsafe partial class X11
{
    public const int ConfigureNotify = 22;
    public const int MappingNotify = 34;
    public const nint StructureNotifyMask = 1 << 17;
    public const int PixelFormatZ = 2;

    /// <summary>El teclado principal, para las funciones de XKB.</summary>
    public const uint CoreKeyboard = 0x100;

    public const uint ShiftMask = 1;

    /// <summary>Lugar del idioma activo dentro del estado que piden las funciones de XKB.</summary>
    public const int GroupShift = 13;

    private const string Library = "libX11.so.6";

    [LibraryImport(Library, EntryPoint = "XInitThreads")]
    public static partial int InitThreads();

    [LibraryImport(Library, EntryPoint = "XOpenDisplay", StringMarshalling = StringMarshalling.Utf8)]
    public static partial nint OpenDisplay(string? name);

    [LibraryImport(Library, EntryPoint = "XCloseDisplay")]
    public static partial int CloseDisplay(nint display);

    [LibraryImport(Library, EntryPoint = "XDefaultScreen")]
    public static partial int DefaultScreen(nint display);

    [LibraryImport(Library, EntryPoint = "XDefaultRootWindow")]
    public static partial nuint DefaultRootWindow(nint display);

    [LibraryImport(Library, EntryPoint = "XDefaultVisual")]
    public static partial nint DefaultVisual(nint display, int screen);

    [LibraryImport(Library, EntryPoint = "XDefaultDepth")]
    public static partial int DefaultDepth(nint display, int screen);

    [LibraryImport(Library, EntryPoint = "XSetErrorHandler")]
    public static partial delegate* unmanaged<nint, ErrorEvent*, int> SetErrorHandler(delegate* unmanaged<nint, ErrorEvent*, int> handler);

    [LibraryImport(Library, EntryPoint = "XSelectInput")]
    public static partial int SelectInput(nint display, nuint window, nint mask);

    [LibraryImport(Library, EntryPoint = "XSync")]
    public static partial int Sync(nint display, int discard);

    [LibraryImport(Library, EntryPoint = "XFlush")]
    public static partial int Flush(nint display);

    [LibraryImport(Library, EntryPoint = "XPending")]
    public static partial int Pending(nint display);

    [LibraryImport(Library, EntryPoint = "XNextEvent")]
    public static partial int NextEvent(nint display, Event* found);

    [LibraryImport(Library, EntryPoint = "XConnectionNumber")]
    public static partial int ConnectionNumber(nint display);

    [LibraryImport(Library, EntryPoint = "XFree")]
    public static partial int Free(nint data);

    [LibraryImport(Library, EntryPoint = "XGetAtomName")]
    public static partial nint GetAtomName(nint display, nuint atom);

    [LibraryImport(Library, EntryPoint = "XQueryPointer")]
    public static partial int QueryPointer(
        nint display, nuint window, out nuint root, out nuint child, out int rootX, out int rootY, out int x, out int y, out uint mask);

    [LibraryImport(Library, EntryPoint = "XDisplayKeycodes")]
    public static partial int DisplayKeycodes(nint display, out int first, out int last);

    [LibraryImport(Library, EntryPoint = "XKeysymToKeycode")]
    public static partial byte KeysymToKeycode(nint display, nuint keysym);

    [LibraryImport(Library, EntryPoint = "XChangeKeyboardMapping")]
    public static partial int ChangeKeyboardMapping(nint display, int firstKeycode, int keysymsPerKeycode, nuint* keysyms, int count);

    [LibraryImport(Library, EntryPoint = "XRefreshKeyboardMapping")]
    public static partial int RefreshKeyboardMapping(Event* change);

    [LibraryImport(Library, EntryPoint = "XkbKeycodeToKeysym")]
    public static partial nuint KeycodeToKeysym(nint display, byte keycode, int group, int level);

    [LibraryImport(Library, EntryPoint = "XkbLookupKeySym")]
    public static partial int LookupKeysym(nint display, byte keycode, uint state, out uint used, out nuint keysym);

    [LibraryImport(Library, EntryPoint = "XkbKeysymToModifiers")]
    public static partial uint KeysymToModifiers(nint display, nuint keysym);

    [LibraryImport(Library, EntryPoint = "XkbGetState")]
    public static partial int GetKeyboardState(nint display, uint device, out KeyboardState state);

    [StructLayout(LayoutKind.Explicit, Size = 192)]
    public struct Event
    {
        [FieldOffset(0)]
        public int Type;

        /// <summary>Solo en los avisos de que cambió una parte de la pantalla.</summary>
        [FieldOffset(64)]
        public Rectangle Damaged;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Rectangle
    {
        public short X;
        public short Y;
        public ushort Width;
        public ushort Height;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct ErrorEvent
    {
        public int Type;
        public nint Display;
        public nuint Resource;
        public nuint Serial;
        public byte Error;
        public byte Request;
        public byte MinorRequest;
    }

    [StructLayout(LayoutKind.Explicit, Size = 32)]
    public struct KeyboardState
    {
        /// <summary>Idioma activo.</summary>
        [FieldOffset(0)]
        public byte Group;

        /// <summary>Bloq Mayús, Bloq Num.</summary>
        [FieldOffset(9)]
        public byte Locked;
    }

    /// <summary>Principio de XImage. Lo que sigue son funciones; solo se usa la que la libera.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct Image
    {
        public int Width;
        public int Height;
        public int OffsetX;
        public int Format;
        public nint Data;
        public int ByteOrder;
        public int BitmapUnit;
        public int BitmapBitOrder;
        public int BitmapPad;
        public int Depth;
        public int BytesPerLine;
        public int BitsPerPixel;
        public nuint RedMask;
        public nuint GreenMask;
        public nuint BlueMask;
        public nint Extra;
        public nint CreateImage;
        public delegate* unmanaged<Image*, int> DestroyImage;
    }
}
