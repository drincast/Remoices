using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using RemoteDevices.Agent.Linux.Native;

namespace RemoteDevices.Agent.Linux.Ui;

/// <summary>GTK solo se puede usar desde el hilo donde corre su ventana.</summary>
internal static unsafe class GtkThread
{
    private static readonly ConcurrentQueue<Action> Waiting = new();

    /// <summary>Lo hace en ese hilo, en orden y sin esperar.</summary>
    public static void Post(Action work)
    {
        Waiting.Enqueue(work);
        Gtk.IdleAdd(&Work, 0);
    }

    [UnmanagedCallersOnly]
    private static int Work(nint data)
    {
        try
        {
            while (Waiting.TryDequeue(out Action? work))
            {
                work();
            }
        }
        catch (Exception error)
        {
            // Una excepción no puede cruzar a GTK.
            Environment.FailFast("Falló la ventana del agente.", error);
        }

        return 0;
    }
}
