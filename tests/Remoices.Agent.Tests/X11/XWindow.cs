using System.Runtime.InteropServices;
using System.Text;
using Remoices.Agent.Linux.Input;
using Remoices.Agent.Linux.Native;
using Native = Remoices.Agent.Linux.Native.X11;

#pragma warning disable CA1416 // solo se usa con un Xvfb abierto

namespace Remoices.Agent.Tests.X11;

/// <summary>Un programa con una ventana que ocupa toda la pantalla: pinta colores y apunta el ratón y las teclas que recibe.</summary>
internal sealed unsafe partial class XWindow : IDisposable
{
    private const nint KeyPressMask = 1, KeyReleaseMask = 2, ButtonPressMask = 4, ButtonReleaseMask = 8;

    private readonly XConnection _x;
    private readonly nuint _window;
    private readonly nint _pen;

    public XWindow(string display)
    {
        _x = XConnection.Open(display);
        _window = XCreateSimpleWindow(_x.Display, _x.Root, 0, 0, XServer.Width, XServer.Height, 0, 0, 0);
        Native.SelectInput(_x.Display, _window, KeyPressMask | KeyReleaseMask | ButtonPressMask | ButtonReleaseMask);
        XMapRaised(_x.Display, _window);
        Native.Sync(_x.Display, 0);
        XSetInputFocus(_x.Display, _window, 0, 0);
        _pen = XCreateGC(_x.Display, _window, 0, 0);
        Native.Sync(_x.Display, 0);
    }

    public void Paint(uint color, int x, int y, uint width, uint height)
    {
        XSetForeground(_x.Display, _pen, color);
        XFillRectangle(_x.Display, _window, _pen, x, y, width, height);
        Native.Sync(_x.Display, 0);
    }

    /// <summary>Lee el teclado ya, como casi todos los programas al abrirse. Sin esto lo lee al recibir la primera tecla.</summary>
    public void ReadKeyboard() => Native.LookupKeysym(_x.Display, 0, 0, out _, out _);

    /// <summary>Lo que recibió hasta ahora, en orden: «K» es una tecla abajo y «M» un cambio del teclado.</summary>
    public string TakeOrder()
    {
        var order = new StringBuilder();
        Native.Sync(_x.Display, 0);
        while (Native.Pending(_x.Display) > 0)
        {
            Native.Event found;
            Native.NextEvent(_x.Display, &found);
            order.Append(found.Type switch { 2 => "K", Native.MappingNotify => "M", _ => "" });
        }

        return order.ToString();
    }

    /// <summary>Lo que recibió hasta ahora. «+» es abajo y «-» es arriba. Las teclas salen como lo que escriben con lo que se mantiene, y una sin letra como «0».</summary>
    public string Take()
    {
        var seen = new List<string>();
        Native.Sync(_x.Display, 0);
        while (Native.Pending(_x.Display) > 0)
        {
            Native.Event found;
            Native.NextEvent(_x.Display, &found);
            var input = (InputEvent*)&found;
            switch (found.Type)
            {
                case 2:
                case 3:
                    Native.LookupKeysym(_x.Display, (byte)input->Detail, input->State, out _, out nuint keysym);
                    uint unicode = Keysyms.ToUnicode(keysym);
                    seen.Add((found.Type == 2 ? "+" : "-") + (unicode > 32 && unicode != 127 ? new Rune(unicode).ToString() : $"{keysym:X}"));
                    break;
                case 4:
                case 5:
                    seen.Add($"{(found.Type == 4 ? "+" : "-")}{input->Detail}@{input->X},{input->Y}");
                    break;
                case Native.MappingNotify:
                    Native.RefreshKeyboardMapping(&found);
                    break;
            }
        }

        return string.Join(' ', seen);
    }

    public void Dispose() => _x.Dispose();

    [LibraryImport("libX11.so.6")]
    private static partial nuint XCreateSimpleWindow(
        nint display, nuint parent, int x, int y, uint width, uint height, uint borderWidth, nuint border, nuint background);

    [LibraryImport("libX11.so.6")]
    private static partial int XMapRaised(nint display, nuint window);

    [LibraryImport("libX11.so.6")]
    private static partial int XSetInputFocus(nint display, nuint window, int revertTo, nuint time);

    [LibraryImport("libX11.so.6")]
    private static partial nint XCreateGC(nint display, nuint window, nuint mask, nint values);

    [LibraryImport("libX11.so.6")]
    private static partial int XSetForeground(nint display, nint pen, nuint color);

    [LibraryImport("libX11.so.6")]
    private static partial int XFillRectangle(nint display, nuint window, nint pen, int x, int y, uint width, uint height);

    /// <summary>XKeyEvent y XButtonEvent, que son iguales hasta aquí.</summary>
    [StructLayout(LayoutKind.Explicit)]
    private struct InputEvent
    {
        [FieldOffset(64)]
        public int X;

        [FieldOffset(68)]
        public int Y;

        [FieldOffset(80)]
        public uint State;

        /// <summary>Tecla o botón.</summary>
        [FieldOffset(84)]
        public uint Detail;
    }
}
