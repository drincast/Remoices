using System.Diagnostics;
using System.Runtime.InteropServices;
using RemoteDevices.Agent.Core.Screen;
using RemoteDevices.Agent.Linux.Native;
using RemoteDevices.Link.Messages.Screen;

namespace RemoteDevices.Agent.Linux.Screen;

/// <summary>
/// Copia la pantalla por memoria compartida, y solo cuando el servidor X avisa de que algo cambió: una pantalla quieta no gasta.
/// </summary>
internal sealed unsafe class X11Capture : IScreenCapture
{
    private static readonly nuint AllPlanes = nuint.MaxValue;

    private readonly XConnection _x;
    private readonly X11Monitor _monitor;
    private readonly X11Cursor? _cursor;
    private readonly nuint _damage;
    private readonly int _damageEvent;
    private readonly int _screenEvent;
    private X11.Image* _image;
    private XExtensions.SharedSegment* _segment;
    private bool _hasChanged = true;

    /// <param name="display">Servidor X, o null para el de esta sesión.</param>
    /// <param name="id">Pantalla pedida. Si no está, la principal.</param>
    /// <exception cref="ScreenUnavailableException">A este X le falta algo.</exception>
    public X11Capture(string? display, string id)
    {
        try
        {
            _x = XConnection.Open(display);
        }
        catch (InvalidOperationException error)
        {
            throw new ScreenUnavailableException(error.Message, error);
        }

        try
        {
            if (XExtensions.DamageQueryExtension(_x.Display, out _damageEvent, out _) == 0
                || XExtensions.RandRQueryExtension(_x.Display, out _screenEvent, out _) == 0
                || XExtensions.ShmQueryExtension(_x.Display) == 0)
            {
                throw new ScreenUnavailableException("A este servidor X le falta una extensión.");
            }

            // Una pantalla partida a mano en varias solo se nota en el segundo aviso.
            XExtensions.RandRSelectInput(_x.Display, _x.Root, XExtensions.ScreenChangeMask);
            X11.SelectInput(_x.Display, _x.Root, X11.StructureNotifyMask);
            IReadOnlyList<X11Monitor> monitors = X11Monitors.List(_x);
            _monitor = monitors.Count > 0
                ? monitors.FirstOrDefault(monitor => monitor.Name == id, monitors[0])
                : throw new ScreenUnavailableException("No hay ninguna pantalla encendida.");
            Reserve();
            _damage = XExtensions.DamageCreate(_x.Display, _x.Root, XExtensions.DamageReportBoundingBox);
            _cursor = new X11Cursor(display, _monitor);
        }
        catch (DllNotFoundException error)
        {
            Dispose();
            throw new ScreenUnavailableException("Falta una biblioteca de X11.", error);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public int Width => _monitor.Width;

    public int Height => _monitor.Height;

    public ICursorReader? Cursor => _cursor;

    public bool TryCapture(TimeSpan wait, out ScreenPixels pixels)
    {
        long start = Stopwatch.GetTimestamp();
        ReadEvents();
        while (!_hasChanged)
        {
            TimeSpan left = wait - Stopwatch.GetElapsedTime(start);
            if (left <= TimeSpan.Zero)
            {
                pixels = default;
                return false;
            }

            _x.Wait(left);
            ReadEvents();
        }

        // Primero se da por visto y luego se copia: lo que cambie en medio vuelve a avisar.
        _hasChanged = false;
        XExtensions.DamageSubtract(_x.Display, _damage, 0, 0);
        if (XExtensions.ShmGetImage(_x.Display, _x.Root, _image, _monitor.Left, _monitor.Top, AllPlanes) == 0)
        {
            throw new ScreenUnavailableException(ScreenState.Showing, "Cambió la pantalla mientras se copiaba.");
        }

        pixels = new ScreenPixels(_image->Data, _image->BytesPerLine);
        return true;
    }

    public void Dispose()
    {
        _cursor?.Dispose();
        if (_damage != 0)
        {
            XExtensions.DamageDestroy(_x.Display, _damage);
        }

        if (_segment is not null)
        {
            XExtensions.ShmDetach(_x.Display, _segment);
            X11.Sync(_x.Display, 0);
            LibC.SharedDetach(_segment->Address);
            NativeMemory.Free(_segment);
            _segment = null;
        }

        if (_image is not null)
        {
            _image->DestroyImage(_image);
            _image = null;
        }

        _x.Dispose();
    }

    private void Reserve()
    {
        int screen = X11.DefaultScreen(_x.Display);
        var segment = (XExtensions.SharedSegment*)NativeMemory.AllocZeroed((nuint)sizeof(XExtensions.SharedSegment));
        _image = XExtensions.ShmCreateImage(
            _x.Display,
            X11.DefaultVisual(_x.Display, screen),
            (uint)X11.DefaultDepth(_x.Display, screen),
            X11.PixelFormatZ,
            0,
            segment,
            (uint)Width,
            (uint)Height);
        bool isUsual = _image is not null
            && _image->BitsPerPixel == 32
            && (_image->RedMask, _image->GreenMask, _image->BlueMask) == (0xFF0000, 0xFF00, 0xFF);
        int id = isUsual ? LibC.SharedGet(0, (nuint)_image->BytesPerLine * (nuint)Height, LibC.CreatePrivate) : -1;
        nint address = id == -1 ? -1 : LibC.SharedAttach(id, 0, 0);
        if (address == -1)
        {
            NativeMemory.Free(segment);
            LibC.SharedControl(id, LibC.Remove, 0);
            throw new ScreenUnavailableException(isUsual ? "No hay memoria compartida para la pantalla." : "Esta pantalla no usa 24 bits de color.");
        }

        (segment->Id, segment->Address, _image->Data) = (id, address, address);
        _segment = segment;
        XExtensions.ShmAttach(_x.Display, segment);
        bool failed = _x.Failed();

        // Marcada para borrarse: el sistema la libera cuando nadie la use, aunque el agente termine de golpe.
        LibC.SharedControl(id, LibC.Remove, 0);
        if (failed)
        {
            throw new ScreenUnavailableException("El servidor X no aceptó la memoria compartida.");
        }
    }

    private void ReadEvents()
    {
        while (X11.Pending(_x.Display) > 0)
        {
            X11.Event found;
            X11.NextEvent(_x.Display, &found);
            if (found.Type == _damageEvent)
            {
                _hasChanged |= _monitor.Touches(found.Damaged);
                if (!_hasChanged)
                {
                    XExtensions.DamageSubtract(_x.Display, _damage, 0, 0);
                }
            }
            else if (found.Type == _screenEvent || found.Type == X11.ConfigureNotify)
            {
                XExtensions.RandRUpdateConfiguration(&found);
                if (!X11Monitors.List(_x).Contains(_monitor))
                {
                    throw new ScreenUnavailableException(ScreenState.Showing, "Cambió el tamaño o el lugar de la pantalla.");
                }
            }
        }
    }
}
