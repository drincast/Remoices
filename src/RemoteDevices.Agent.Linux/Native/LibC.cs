using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace RemoteDevices.Agent.Linux.Native;

/// <summary>Memoria compartida y espera de eventos.</summary>
internal static unsafe partial class LibC
{
    /// <summary>Crea el trozo de memoria, y solo para esta persona.</summary>
    public const int CreatePrivate = 0x200 | 0x180;

    public const int Remove = 0;
    public const short PollIn = 1;
    public const short PollOut = 4;

    /// <summary>No espera, y no lo heredan otros programas.</summary>
    public const int EventNonBlocking = 0x800 | 0x80000;

    private const string Library = "libc";

    [LibraryImport(Library, EntryPoint = "shmget", SetLastError = true)]
    public static partial int SharedGet(int key, nuint size, int flags);

    [LibraryImport(Library, EntryPoint = "shmat", SetLastError = true)]
    public static partial nint SharedAttach(int id, nint address, int flags);

    [LibraryImport(Library, EntryPoint = "shmdt")]
    public static partial int SharedDetach(nint address);

    [LibraryImport(Library, EntryPoint = "shmctl")]
    public static partial int SharedControl(int id, int command, nint buffer);

    /// <summary>Devuelve al sistema la memoria que ya nadie usa. Solo está en glibc.</summary>
    [LibraryImport(Library, EntryPoint = "malloc_trim")]
    public static partial int Trim(nuint keep);

    [LibraryImport(Library, EntryPoint = "poll")]
    public static partial int Poll(PollEntry* entries, nuint count, int milliseconds);

    [LibraryImport(Library, EntryPoint = "eventfd", SetLastError = true)]
    public static partial int EventFile(uint initial, int flags);

    [LibraryImport(Library, EntryPoint = "read", SetLastError = true)]
    public static partial nint Read(int file, void* data, nuint count);

    [LibraryImport(Library, EntryPoint = "write", SetLastError = true)]
    public static partial nint Write(int file, void* data, nuint count);

    [LibraryImport(Library, EntryPoint = "close")]
    public static partial int Close(int file);

    /// <summary>Espera a que se pueda leer o escribir, o a que el otro lado se cierre.</summary>
    /// <returns>Falso si se acabó el tiempo.</returns>
    public static bool WaitFor(SafeFileHandle file, short what, TimeSpan limit)
    {
        var entry = new PollEntry { File = (int)file.DangerousGetHandle(), Wanted = what };
        return limit > TimeSpan.Zero && Poll(&entry, 1, (int)Math.Ceiling(limit.TotalMilliseconds)) > 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PollEntry
    {
        public int File;
        public short Wanted;
        public short Found;
    }
}
