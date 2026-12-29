using System.Runtime.InteropServices;

namespace RemoteDevices.Agent.Linux.Native;

/// <summary>PipeWire: por donde un escritorio Wayland entrega la imagen de una pantalla que dejó ver.</summary>
internal static unsafe partial class PipeWireLibrary
{
    /// <summary>Se conecta sola a quien envía, y deja la memoria lista para leer.</summary>
    public const uint AutoConnectAndMap = 1 | 4;

    private const string Library = "libpipewire-0.3.so.0";

    [LibraryImport(Library, EntryPoint = "pw_init")]
    public static partial void Init(nint argumentCount, nint arguments);

    [LibraryImport(Library, EntryPoint = "pw_thread_loop_new", StringMarshalling = StringMarshalling.Utf8)]
    public static partial nint LoopNew(string name, nint properties);

    [LibraryImport(Library, EntryPoint = "pw_thread_loop_get_loop")]
    public static partial nint LoopGet(nint loop);

    [LibraryImport(Library, EntryPoint = "pw_thread_loop_start")]
    public static partial int LoopStart(nint loop);

    [LibraryImport(Library, EntryPoint = "pw_thread_loop_stop")]
    public static partial void LoopStop(nint loop);

    [LibraryImport(Library, EntryPoint = "pw_thread_loop_destroy")]
    public static partial void LoopDestroy(nint loop);

    [LibraryImport(Library, EntryPoint = "pw_thread_loop_lock")]
    public static partial void LoopLock(nint loop);

    [LibraryImport(Library, EntryPoint = "pw_thread_loop_unlock")]
    public static partial void LoopUnlock(nint loop);

    [LibraryImport(Library, EntryPoint = "pw_context_new")]
    public static partial nint ContextNew(nint loop, nint properties, nuint extra);

    [LibraryImport(Library, EntryPoint = "pw_context_destroy")]
    public static partial void ContextDestroy(nint context);

    /// <summary>Se queda con el archivo: lo cierra al desconectar.</summary>
    [LibraryImport(Library, EntryPoint = "pw_context_connect_fd", SetLastError = true)]
    public static partial nint ContextConnect(nint context, int file, nint properties, nuint extra);

    [LibraryImport(Library, EntryPoint = "pw_core_disconnect")]
    public static partial int CoreDisconnect(nint core);

    [LibraryImport(Library, EntryPoint = "pw_stream_new", StringMarshalling = StringMarshalling.Utf8)]
    public static partial nint StreamNew(nint core, string name, nint properties);

    [LibraryImport(Library, EntryPoint = "pw_stream_destroy")]
    public static partial void StreamDestroy(nint stream);

    [LibraryImport(Library, EntryPoint = "pw_stream_add_listener")]
    public static partial void StreamAddListener(nint stream, Hook* hook, StreamEvents* events, nint data);

    [LibraryImport(Library, EntryPoint = "pw_stream_connect")]
    public static partial int StreamConnect(nint stream, int direction, uint target, uint flags, nint* parameters, uint count);

    [LibraryImport(Library, EntryPoint = "pw_stream_update_params")]
    public static partial int StreamUpdateParameters(nint stream, nint* parameters, uint count);

    [LibraryImport(Library, EntryPoint = "pw_stream_dequeue_buffer")]
    public static partial StreamBuffer* StreamDequeue(nint stream);

    [LibraryImport(Library, EntryPoint = "pw_stream_queue_buffer")]
    public static partial int StreamQueue(nint stream, StreamBuffer* buffer);

    /// <summary>Lo usa la biblioteca por dentro. Solo hay que guardarle el sitio.</summary>
    [StructLayout(LayoutKind.Sequential, Size = 48)]
    public struct Hook;

    [StructLayout(LayoutKind.Sequential)]
    public struct StreamEvents
    {
        public uint Version;
        public nint Destroyed;
        public delegate* unmanaged<nint, int, int, byte*, void> StateChanged;
        public nint ControlChanged;
        public nint AreaChanged;
        public delegate* unmanaged<nint, uint, byte*, void> ParameterChanged;
        public nint BufferAdded;
        public delegate* unmanaged<nint, StreamBuffer*, void> BufferRemoved;
        public delegate* unmanaged<nint, void> Process;
        public nint Drained;
        public nint Command;
        public nint Triggered;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct StreamBuffer
    {
        public Buffer* Content;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Buffer
    {
        public uint MetaCount;
        public uint DataCount;
        public Meta* Metas;
        public Data* Datas;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Meta
    {
        public uint Type;
        public uint Size;
        public byte* Content;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Data
    {
        public uint Type;
        public uint Flags;
        public long File;
        public uint MapOffset;
        public uint MaximumSize;
        public byte* Address;
        public Chunk* Chunk;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Chunk
    {
        public uint Offset;
        public uint Size;
        public int Stride;
        public uint Flags;
    }

    /// <summary>El puntero, que viaja junto a la imagen. Las posiciones se cuentan desde el principio de la estructura.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct CursorMeta
    {
        public uint Id;
        public uint Flags;
        public int X;
        public int Y;
        public int HotX;
        public int HotY;
        public uint BitmapOffset;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BitmapMeta
    {
        public uint Format;
        public int Width;
        public int Height;
        public int Stride;
        public uint Offset;
    }
}
