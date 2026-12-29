using System.Runtime.InteropServices;

namespace RemoteDevices.Agent.Windows.Native;

/// <summary>Portapapeles y elección de archivos. Los nombres son los del sistema.</summary>
internal static unsafe partial class ClipboardApi
{
    public const uint UnicodeText = 13;
    public const uint WmClipboardUpdate = 0x031D;
    public const uint MoveableMemory = 0x0002;

    /// <summary>Una ventana que solo recibe mensajes y no se ve.</summary>
    public static readonly nint MessageOnly = -3;

    [LibraryImport("user32", SetLastError = true)]
    public static partial int AddClipboardFormatListener(nint window);

    [LibraryImport("user32")]
    public static partial int RemoveClipboardFormatListener(nint window);

    [LibraryImport("user32")]
    public static partial int IsClipboardFormatAvailable(uint format);

    [LibraryImport("user32", SetLastError = true)]
    public static partial int OpenClipboard(nint window);

    [LibraryImport("user32")]
    public static partial int CloseClipboard();

    [LibraryImport("user32", SetLastError = true)]
    public static partial int EmptyClipboard();

    [LibraryImport("user32")]
    public static partial nint GetClipboardData(uint format);

    [LibraryImport("user32", SetLastError = true)]
    public static partial nint SetClipboardData(uint format, nint memory);

    [LibraryImport("user32")]
    public static partial nint GetClipboardOwner();

    [LibraryImport("kernel32", SetLastError = true)]
    public static partial nint GlobalAlloc(uint flags, nuint size);

    [LibraryImport("kernel32")]
    public static partial nint GlobalFree(nint memory);

    [LibraryImport("kernel32")]
    public static partial nuint GlobalSize(nint memory);

    [LibraryImport("kernel32")]
    public static partial void* GlobalLock(nint memory);

    [LibraryImport("kernel32")]
    public static partial int GlobalUnlock(nint memory);
}

/// <summary>La ventana de Windows para elegir un archivo.</summary>
internal static unsafe partial class FileDialogApi
{
    public const uint Explorer = 0x00080000;
    public const uint FileMustExist = 0x00001000;
    public const uint PathMustExist = 0x00000800;
    public const uint HideReadOnly = 0x00000004;
    public const uint KeepFolder = 0x00000008;

    [LibraryImport("comdlg32", EntryPoint = "GetOpenFileNameW")]
    public static partial int GetOpenFileName(OpenFileName* options);

    [StructLayout(LayoutKind.Sequential)]
    public struct OpenFileName
    {
        public uint Size;
        public nint Owner;
        public nint Instance;
        public char* Filter;
        public char* CustomFilter;
        public uint MaximumCustomFilter;
        public uint FilterIndex;
        public char* File;
        public uint MaximumFile;
        public char* FileTitle;
        public uint MaximumFileTitle;
        public char* InitialFolder;
        public char* Title;
        public uint Flags;
        public ushort FileOffset;
        public ushort FileExtension;
        public char* DefaultExtension;
        public nint CustomData;
        public nint Hook;
        public char* TemplateName;
        public nint Reserved;
        public uint ReservedNumber;
        public uint MoreFlags;
    }
}
