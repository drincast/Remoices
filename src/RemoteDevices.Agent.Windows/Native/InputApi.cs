using System.Runtime.InteropServices;

namespace RemoteDevices.Agent.Windows.Native;

/// <summary>INPUT de Windows. Es una unión: solo vale la parte que dice <see cref="Type"/>.</summary>
[StructLayout(LayoutKind.Explicit, Size = 40)]
internal struct InputEvent
{
    public const uint Mouse = 0;
    public const uint Keyboard = 1;

    [FieldOffset(0)]
    public uint Type;

    [FieldOffset(8)]
    public MouseEvent Pointer;

    [FieldOffset(8)]
    public KeyboardEvent Key;
}

[StructLayout(LayoutKind.Sequential)]
internal struct MouseEvent
{
    public const uint Move = 0x0001;
    public const uint LeftDown = 0x0002;
    public const uint LeftUp = 0x0004;
    public const uint RightDown = 0x0008;
    public const uint RightUp = 0x0010;
    public const uint MiddleDown = 0x0020;
    public const uint MiddleUp = 0x0040;
    public const uint ExtraDown = 0x0080;
    public const uint ExtraUp = 0x0100;
    public const uint Wheel = 0x0800;
    public const uint HorizontalWheel = 0x1000;
    public const uint VirtualDesktop = 0x4000;
    public const uint Absolute = 0x8000;

    public int X;
    public int Y;
    public int Data;
    public uint Flags;
    public uint Time;
    public nint Extra;
}

[StructLayout(LayoutKind.Sequential)]
internal struct KeyboardEvent
{
    public const uint Extended = 0x0001;
    public const uint Up = 0x0002;
    public const uint Unicode = 0x0004;

    public ushort VirtualKey;
    public ushort ScanCode;
    public uint Flags;
    public uint Time;
    public nint Extra;
}

/// <summary>Funciones de Windows para mover el ratón y pulsar teclas. Los nombres son los del sistema.</summary>
internal static unsafe partial class InputApi
{
    public const int VirtualScreenX = 76;
    public const int VirtualScreenY = 77;
    public const int VirtualScreenWidth = 78;
    public const int VirtualScreenHeight = 79;
    public const int SwappedButtons = 23;

    public const int CapsLock = 0x14;
    public const uint ToScanCode = 0;

    public const uint ProcessQueryLimited = 0x1000;
    public const uint TokenQuery = 0x0008;
    public const int TokenIntegrityLevel = 25;

    [LibraryImport("user32", SetLastError = true)]
    public static partial uint SendInput(uint count, InputEvent* events, int size);

    [LibraryImport("user32")]
    public static partial int GetSystemMetrics(int index);

    [LibraryImport("user32")]
    public static partial short GetKeyState(int virtualKey);

    [LibraryImport("user32")]
    public static partial nint GetForegroundWindow();

    [LibraryImport("user32")]
    public static partial uint GetWindowThreadProcessId(nint window, out uint process);

    [LibraryImport("user32")]
    public static partial nint GetKeyboardLayout(uint thread);

    [LibraryImport("user32", EntryPoint = "VkKeyScanExW")]
    public static partial short VkKeyScanEx(ushort character, nint layout);

    [LibraryImport("user32", EntryPoint = "MapVirtualKeyExW")]
    public static partial uint MapVirtualKeyEx(uint code, uint type, nint layout);

    [LibraryImport("kernel32")]
    public static partial nint GetCurrentProcess();

    [LibraryImport("kernel32")]
    public static partial nint OpenProcess(uint access, int inherit, uint process);

    [LibraryImport("kernel32")]
    public static partial int CloseHandle(nint handle);

    [LibraryImport("advapi32")]
    public static partial int OpenProcessToken(nint process, uint access, out nint token);

    [LibraryImport("advapi32")]
    public static partial int GetTokenInformation(nint token, int kind, void* information, uint size, out uint needed);

    [LibraryImport("advapi32")]
    public static partial byte* GetSidSubAuthorityCount(nint sid);

    [LibraryImport("advapi32")]
    public static partial uint* GetSidSubAuthority(nint sid, uint index);
}
