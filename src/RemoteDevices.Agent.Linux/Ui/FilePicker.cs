using System.Runtime.InteropServices;
using RemoteDevices.Agent.Core;
using RemoteDevices.Agent.Linux.Native;

namespace RemoteDevices.Agent.Linux.Ui;

/// <summary>Pregunta qué archivo enviar, con la ventana de siempre del escritorio.</summary>
internal static class FilePicker
{
    /// <summary>Atiende las demás ventanas mientras espera. Solo desde el hilo de GTK.</summary>
    /// <returns>Null si la persona se arrepintió.</returns>
    public static string? Ask()
    {
        nint dialog = Gtk.FileChooserNew(AgentText.PickFile, 0, Gtk.FileChooserOpen, AgentText.PickFileAccept, AgentText.PickFileCancel);
        try
        {
            if (Gtk.NativeDialogRun(dialog) != Gtk.ResponseAccept)
            {
                return null;
            }

            nint name = Gtk.FileChooserGetName(dialog);
            string? path = Marshal.PtrToStringUTF8(name);
            Gtk.Free(name);
            return path;
        }
        finally
        {
            Gtk.Unref(dialog);
        }
    }
}
