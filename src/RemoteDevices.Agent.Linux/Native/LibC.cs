using System.Runtime.InteropServices;

namespace RemoteDevices.Agent.Linux.Native;

/// <summary>Memoria compartida y espera de eventos.</summary>
internal static unsafe partial class LibC
{
    /// <summary>Crea el trozo de memoria, y solo para esta persona.</summary>
    public const int CreatePrivate = 0x200 | 0x180;

    public const int Remove = 0;
    public const short PollIn = 1;

    private const string Library = "libc";

    [LibraryImport(Library, EntryPoint = "shmget", SetLastError = true)]
    public static partial int SharedGet(int key, nuint size, int flags);

    [LibraryImport(Library, EntryPoint = "shmat", SetLastError = true)]
    public static partial nint SharedAttach(int id, nint address, int flags);

    [LibraryImport(Library, EntryPoint = "shmdt")]
    public static partial int SharedDetach(nint address);

    [LibraryImport(Library, EntryPoint = "shmctl")]
    public static partial int SharedControl(int id, int command, nint buffer);

    [LibraryImport(Library, EntryPoint = "poll")]
    public static partial int Poll(PollEntry* entries, nuint count, int milliseconds);

    [StructLayout(LayoutKind.Sequential)]
    public struct PollEntry
    {
        public int File;
        public short Wanted;
        public short Found;
    }
}
