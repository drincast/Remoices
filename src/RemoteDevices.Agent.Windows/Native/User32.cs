using System.Runtime.InteropServices;

namespace RemoteDevices.Agent.Windows.Native;

[StructLayout(LayoutKind.Sequential)]
internal struct Rect
{
    public int Left;
    public int Top;
    public int Right;
    public int Bottom;

    public readonly int Width => Right - Left;

    public readonly int Height => Bottom - Top;
}

[StructLayout(LayoutKind.Sequential)]
internal struct Msg
{
    public nint Window;
    public uint Message;
    public nint WParam;
    public nint LParam;
    public uint Time;
    public int X;
    public int Y;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct WindowClass
{
    public uint Size;
    public uint Style;
    public delegate* unmanaged<nint, uint, nint, nint, nint> Procedure;
    public int ClassExtra;
    public int WindowExtra;
    public nint Instance;
    public nint Icon;
    public nint Cursor;
    public nint Background;
    public char* MenuName;
    public char* ClassName;
    public nint SmallIcon;
}

/// <summary>Funciones de ventanas de Windows. Los nombres son los del sistema.</summary>
internal static unsafe partial class User32
{
    public const uint WmDestroy = 0x0002;
    public const uint WmSize = 0x0005;
    public const uint WmClose = 0x0010;
    public const uint WmSetFont = 0x0030;
    public const uint WmGetMinMaxInfo = 0x0024;
    public const uint WmCommand = 0x0111;
    public const uint WmDpiChanged = 0x02E0;
    public const uint WmApp = 0x8000;

    public const uint WsOverlappedWindow = 0x00CF0000;
    public const uint WsCaption = 0x00C00000;
    public const uint WsPopup = 0x80000000;
    public const uint WsBorder = 0x00800000;
    public const uint WsChild = 0x40000000;
    public const uint WsVisible = 0x10000000;
    public const uint WsTabStop = 0x00010000;
    public const uint WsVScroll = 0x00200000;

    public const uint WsExTopmost = 0x00000008;
    public const uint WsExToolWindow = 0x00000080;
    public const uint WsExClientEdge = 0x00000200;
    public const uint WsExNoActivate = 0x08000000;

    public const uint LbAddString = 0x0180;
    public const uint LbResetContent = 0x0184;
    public const uint LbSetCurSel = 0x0186;
    public const uint LbGetCurSel = 0x0188;
    public const uint LbsNoIntegralHeight = 0x0100;
    public const uint LbsNotify = 0x0001;

    public const uint SwpNoSize = 0x0001;
    public const uint SwpNoZOrder = 0x0004;
    public const uint SwpNoActivate = 0x0010;
    public const uint SwpShowWindow = 0x0040;

    public const uint RdwInvalidate = 0x0001;
    public const uint RdwErase = 0x0004;
    public const uint RdwAllChildren = 0x0080;

    public const int SwHide = 0;
    public const int SwShow = 5;
    public const int SwShowNoActivate = 4;

    public const uint MonitorDefaultToPrimary = 1;

    public static readonly nint HwndTopmost = -1;

    [LibraryImport("user32", EntryPoint = "RegisterClassExW", SetLastError = true)]
    public static partial ushort RegisterClassEx(in WindowClass windowClass);

    [LibraryImport("user32", EntryPoint = "CreateWindowExW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    public static partial nint CreateWindowEx(
        uint extendedStyle, string className, string text, uint style,
        int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);

    [LibraryImport("user32", EntryPoint = "DefWindowProcW")]
    public static partial nint DefWindowProc(nint window, uint message, nint wParam, nint lParam);

    [LibraryImport("user32", EntryPoint = "GetMessageW")]
    public static partial int GetMessage(out Msg message, nint window, uint first, uint last);

    [LibraryImport("user32")]
    public static partial int TranslateMessage(in Msg message);

    [LibraryImport("user32", EntryPoint = "DispatchMessageW")]
    public static partial nint DispatchMessage(in Msg message);

    [LibraryImport("user32", EntryPoint = "IsDialogMessageW")]
    public static partial int IsDialogMessage(nint dialog, in Msg message);

    [LibraryImport("user32", EntryPoint = "PostMessageW")]
    public static partial int PostMessage(nint window, uint message, nint wParam, nint lParam);

    [LibraryImport("user32", EntryPoint = "SendMessageW")]
    public static partial nint SendMessage(nint window, uint message, nint wParam, nint lParam);

    [LibraryImport("user32", EntryPoint = "SendMessageW", StringMarshalling = StringMarshalling.Utf16)]
    public static partial nint SendText(nint window, uint message, nint wParam, string text);

    [LibraryImport("user32", EntryPoint = "SetWindowTextW", StringMarshalling = StringMarshalling.Utf16)]
    public static partial int SetWindowText(nint window, string text);

    [LibraryImport("user32")]
    public static partial void PostQuitMessage(int code);

    [LibraryImport("user32")]
    public static partial int DestroyWindow(nint window);

    [LibraryImport("user32")]
    public static partial int ShowWindow(nint window, int command);

    [LibraryImport("user32")]
    public static partial int IsWindowVisible(nint window);

    [LibraryImport("user32")]
    public static partial int EnableWindow(nint window, int enable);

    [LibraryImport("user32")]
    public static partial int MoveWindow(nint window, int x, int y, int width, int height, int repaint);

    [LibraryImport("user32")]
    public static partial int RedrawWindow(nint window, nint area, nint region, uint flags);

    [LibraryImport("user32")]
    public static partial int SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [LibraryImport("user32")]
    public static partial int GetClientRect(nint window, out Rect rect);

    [LibraryImport("user32")]
    public static partial int AdjustWindowRectEx(ref Rect rect, uint style, int menu, uint extendedStyle);

    [LibraryImport("user32", EntryPoint = "SystemParametersInfoW")]
    public static partial int SystemParametersInfo(uint action, uint parameter, void* data, uint flags);

    [LibraryImport("user32", EntryPoint = "LoadCursorW")]
    public static partial nint LoadCursor(nint instance, nint name);

    [LibraryImport("user32", EntryPoint = "MessageBoxW", StringMarshalling = StringMarshalling.Utf16)]
    public static partial int MessageBox(nint owner, string text, string caption, uint type);

    [LibraryImport("user32")]
    public static partial uint GetDpiForWindow(nint window);

    [LibraryImport("user32")]
    public static partial uint GetDpiForSystem();

    [LibraryImport("user32")]
    public static partial int SetProcessDpiAwarenessContext(nint context);
}

internal static partial class Gdi32
{
    [LibraryImport("gdi32", EntryPoint = "CreateFontW", StringMarshalling = StringMarshalling.Utf16)]
    public static partial nint CreateFont(
        int height, int width, int escapement, int orientation, int weight, uint italic, uint underline, uint strikeOut,
        uint charSet, uint outPrecision, uint clipPrecision, uint quality, uint pitchAndFamily, string face);

    [LibraryImport("gdi32")]
    public static partial int DeleteObject(nint handle);
}

internal static partial class Kernel32
{
    [LibraryImport("kernel32", EntryPoint = "GetModuleHandleW")]
    public static partial nint GetModuleHandle(nint name);
}
