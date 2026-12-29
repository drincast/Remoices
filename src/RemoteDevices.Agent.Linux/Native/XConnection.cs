using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace RemoteDevices.Agent.Linux.Native;

/// <summary>
/// Una conexión con el servidor X. Cada hilo usa la suya. Sin esto, cualquier error de X cerraría el agente: es lo que hace
/// la biblioteca si nadie se encarga.
/// </summary>
internal sealed unsafe class XConnection : IDisposable
{
    private static readonly ConcurrentDictionary<nint, byte> Errors = [];
    private static readonly Lock Opening = new();
    private static delegate* unmanaged<nint, X11.ErrorEvent*, int> s_previous;
    private static bool s_handling;

    private XConnection(nint display) => (Display, Root) = (display, X11.DefaultRootWindow(display));

    public nint Display { get; }

    public nuint Root { get; }

    /// <summary>Hay que llamarlo antes que a cualquier otra cosa de X, también antes que a GTK.</summary>
    public static void Prepare()
    {
        try
        {
            X11.InitThreads();
        }
        catch (DllNotFoundException)
        {
            // Un escritorio Wayland puede no tener X.
        }
    }

    /// <param name="name">Cuál, o null para el de esta sesión.</param>
    /// <exception cref="InvalidOperationException">No hay un servidor X, o faltan sus bibliotecas.</exception>
    public static XConnection Open(string? name)
    {
        try
        {
            lock (Opening)
            {
                nint display = X11.OpenDisplay(name);
                if (display == 0)
                {
                    throw new InvalidOperationException("No hay un servidor X al que conectarse.");
                }

                Errors[display] = 0;
                if (!s_handling)
                {
                    s_handling = true;
                    s_previous = X11.SetErrorHandler(&OnError);
                }

                return new XConnection(display);
            }
        }
        catch (DllNotFoundException error)
        {
            throw new InvalidOperationException("Falta una biblioteca de X11.", error);
        }
    }

    /// <summary>Espera a que el servidor haga lo pedido, y dice si algo salió mal desde la última vez.</summary>
    public bool Failed()
    {
        X11.Sync(Display, 0);
        return Errors.TryGetValue(Display, out byte error) && error != 0 && Errors.TryUpdate(Display, 0, error);
    }

    /// <summary>Espera a que llegue un evento.</summary>
    public void Wait(TimeSpan limit)
    {
        var entry = new LibC.PollEntry { File = X11.ConnectionNumber(Display), Wanted = LibC.PollIn };
        LibC.Poll(&entry, 1, (int)Math.Ceiling(limit.TotalMilliseconds));
    }

    /// <summary>Espera a que llegue un evento o a que alguien despierte a este hilo.</summary>
    public void Wait(Wakeup wakeup)
    {
        LibC.PollEntry* entries = stackalloc LibC.PollEntry[]
        {
            new() { File = X11.ConnectionNumber(Display), Wanted = LibC.PollIn },
            new() { File = wakeup.File, Wanted = LibC.PollIn },
        };
        LibC.Poll(entries, 2, -1);
        if (entries[1].Found != 0)
        {
            wakeup.Clear();
        }
    }

    public void Dispose()
    {
        X11.CloseDisplay(Display);
        Errors.TryRemove(Display, out _);
    }

    [UnmanagedCallersOnly]
    private static int OnError(nint display, X11.ErrorEvent* error)
    {
        if (Errors.ContainsKey(display))
        {
            Errors[display] = error->Error;
            return 0;
        }

        return s_previous is null ? 0 : s_previous(display, error);
    }
}
