using System.Runtime.InteropServices;

namespace RemoteDevices.Agent.Linux.Native;

/// <summary>Lo de X11 para copiar y pegar entre programas, que se pasan los datos por propiedades de sus ventanas.</summary>
internal static unsafe partial class XSelections
{
    public const int PropertyNotify = 28;
    public const int SelectionClear = 29;
    public const int SelectionRequest = 30;
    public const int SelectionNotify = 31;

    public const nint PropertyChangeMask = 1 << 22;
    public const nuint OwnerChangeMask = 1;
    public const int PropertyNewValue = 0;
    public const int PropertyReplace = 0;

    private const string Library = "libX11.so.6";

    [LibraryImport(Library, EntryPoint = "XInternAtom", StringMarshalling = StringMarshalling.Utf8)]
    public static partial nuint Atom(nint display, string name, int onlyIfExists);

    [LibraryImport(Library, EntryPoint = "XCreateSimpleWindow")]
    public static partial nuint CreateWindow(
        nint display, nuint parent, int x, int y, uint width, uint height, uint borderWidth, nuint border, nuint background);

    [LibraryImport(Library, EntryPoint = "XSetSelectionOwner")]
    public static partial int SetOwner(nint display, nuint selection, nuint window, nuint time);

    [LibraryImport(Library, EntryPoint = "XGetSelectionOwner")]
    public static partial nuint GetOwner(nint display, nuint selection);

    [LibraryImport(Library, EntryPoint = "XConvertSelection")]
    public static partial int Convert(nint display, nuint selection, nuint target, nuint property, nuint window, nuint time);

    [LibraryImport(Library, EntryPoint = "XChangeProperty")]
    public static partial int ChangeProperty(
        nint display, nuint window, nuint property, nuint type, int format, int mode, void* data, int count);

    [LibraryImport(Library, EntryPoint = "XDeleteProperty")]
    public static partial int DeleteProperty(nint display, nuint window, nuint property);

    /// <param name="display">Conexión.</param>
    /// <param name="window">De qué ventana.</param>
    /// <param name="property">Cuál.</param>
    /// <param name="offset">Desde dónde, en grupos de 4 bytes.</param>
    /// <param name="length">Cuánto, en grupos de 4 bytes.</param>
    /// <param name="delete">La quita si se leyó entera.</param>
    /// <param name="wanted">De qué tipo, o cero si da igual.</param>
    /// <param name="type">De qué tipo es.</param>
    /// <param name="format">Bits de cada elemento.</param>
    /// <param name="count">Cuántos elementos llegaron.</param>
    /// <param name="left">Bytes que quedaron sin leer.</param>
    /// <param name="data">Hay que liberarlo.</param>
    /// <returns>Cero si salió bien.</returns>
    [LibraryImport(Library, EntryPoint = "XGetWindowProperty")]
    public static partial int GetProperty(
        nint display, nuint window, nuint property, nint offset, nint length, int delete, nuint wanted,
        out nuint type, out int format, out nuint count, out nuint left, out nint data);

    [LibraryImport(Library, EntryPoint = "XSendEvent")]
    public static partial int SendEvent(nint display, nuint window, int propagate, nint mask, X11.Event* what);

    [LibraryImport(Library, EntryPoint = "XExtendedMaxRequestSize")]
    public static partial nint LargestLongRequest(nint display);

    [LibraryImport(Library, EntryPoint = "XMaxRequestSize")]
    public static partial nint LargestRequest(nint display);

    /// <summary>Otro programa pide lo copiado.</summary>
    [StructLayout(LayoutKind.Explicit)]
    public struct RequestEvent
    {
        [FieldOffset(40)]
        public nuint Requestor;

        [FieldOffset(48)]
        public nuint Selection;

        [FieldOffset(56)]
        public nuint Target;

        [FieldOffset(64)]
        public nuint Property;

        [FieldOffset(72)]
        public nuint Time;
    }

    /// <summary>La respuesta a un pedido. Sin propiedad, es que no.</summary>
    [StructLayout(LayoutKind.Explicit)]
    public struct NotifyEvent
    {
        [FieldOffset(32)]
        public nuint Requestor;

        [FieldOffset(40)]
        public nuint Selection;

        [FieldOffset(48)]
        public nuint Target;

        [FieldOffset(56)]
        public nuint Property;

        [FieldOffset(64)]
        public nuint Time;
    }

    /// <summary>Cambió una propiedad de una ventana.</summary>
    [StructLayout(LayoutKind.Explicit)]
    public struct PropertyEvent
    {
        [FieldOffset(40)]
        public nuint Property;

        [FieldOffset(56)]
        public int State;
    }

    /// <summary>Alguien copió algo.</summary>
    [StructLayout(LayoutKind.Explicit)]
    public struct OwnerEvent
    {
        [FieldOffset(48)]
        public nuint Owner;

        [FieldOffset(64)]
        public nuint Time;
    }
}
