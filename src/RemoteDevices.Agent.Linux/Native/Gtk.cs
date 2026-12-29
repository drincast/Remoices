using System.Runtime.InteropServices;

namespace RemoteDevices.Agent.Linux.Native;

/// <summary>Funciones de GTK 3, que traen casi todos los escritorios Linux. Los nombres son los del sistema.</summary>
internal static unsafe partial class Gtk
{
    public const int WindowToplevel = 0;
    public const int OrientationHorizontal = 0;
    public const int OrientationVertical = 1;
    public const int AlignStart = 1;
    public const int PolicyAutomatic = 1;
    public const int WindowPositionTopCenter = 1;
    public const int TypeHintNotification = 9;

    public const int FileChooserOpen = 0;
    public const int ResponseAccept = -3;

    private const string Library = "libgtk-3.so.0";
    private const string Gdk = "libgdk-3.so.0";
    private const string GObject = "libgobject-2.0.so.0";
    private const string GLib = "libglib-2.0.so.0";

    [LibraryImport(Gdk, EntryPoint = "gdk_keyval_to_unicode")]
    public static partial uint KeyvalToUnicode(uint keysym);

    [LibraryImport(Gdk, EntryPoint = "gdk_unicode_to_keyval")]
    public static partial uint UnicodeToKeyval(uint character);

    [LibraryImport(Library, EntryPoint = "gtk_init_check")]
    public static partial int InitCheck(nint argc, nint argv);

    [LibraryImport(Library, EntryPoint = "gtk_main")]
    public static partial void Main();

    [LibraryImport(Library, EntryPoint = "gtk_main_quit")]
    public static partial void MainQuit();

    [LibraryImport(Library, EntryPoint = "gtk_window_new")]
    public static partial nint WindowNew(int type);

    [LibraryImport(Library, EntryPoint = "gtk_window_set_title", StringMarshalling = StringMarshalling.Utf8)]
    public static partial void WindowSetTitle(nint window, string title);

    [LibraryImport(Library, EntryPoint = "gtk_window_set_default_size")]
    public static partial void WindowSetDefaultSize(nint window, int width, int height);

    [LibraryImport(Library, EntryPoint = "gtk_window_set_keep_above")]
    public static partial void WindowSetKeepAbove(nint window, int above);

    [LibraryImport(Library, EntryPoint = "gtk_window_stick")]
    public static partial void WindowStick(nint window);

    [LibraryImport(Library, EntryPoint = "gtk_window_set_accept_focus")]
    public static partial void WindowSetAcceptFocus(nint window, int accept);

    [LibraryImport(Library, EntryPoint = "gtk_window_set_skip_taskbar_hint")]
    public static partial void WindowSetSkipTaskbar(nint window, int skip);

    [LibraryImport(Library, EntryPoint = "gtk_window_set_decorated")]
    public static partial void WindowSetDecorated(nint window, int decorated);

    [LibraryImport(Library, EntryPoint = "gtk_window_set_resizable")]
    public static partial void WindowSetResizable(nint window, int resizable);

    [LibraryImport(Library, EntryPoint = "gtk_window_move")]
    public static partial void WindowMove(nint window, int x, int y);

    [LibraryImport(Library, EntryPoint = "gtk_window_get_size")]
    public static partial void WindowGetSize(nint window, out int width, out int height);

    [LibraryImport(Library, EntryPoint = "gtk_window_present")]
    public static partial void WindowPresent(nint window);

    [LibraryImport(Library, EntryPoint = "gtk_box_new")]
    public static partial nint BoxNew(int orientation, int spacing);

    [LibraryImport(Library, EntryPoint = "gtk_box_pack_start")]
    public static partial void BoxPackStart(nint box, nint child, int expand, int fill, uint padding);

    [LibraryImport(Library, EntryPoint = "gtk_container_add")]
    public static partial void ContainerAdd(nint container, nint child);

    [LibraryImport(Library, EntryPoint = "gtk_container_set_border_width")]
    public static partial void ContainerSetBorderWidth(nint container, uint width);

    [LibraryImport(Library, EntryPoint = "gtk_label_new", StringMarshalling = StringMarshalling.Utf8)]
    public static partial nint LabelNew(string text);

    [LibraryImport(Library, EntryPoint = "gtk_label_set_text", StringMarshalling = StringMarshalling.Utf8)]
    public static partial void LabelSetText(nint label, string text);

    [LibraryImport(Library, EntryPoint = "gtk_label_set_markup", StringMarshalling = StringMarshalling.Utf8)]
    public static partial void LabelSetMarkup(nint label, string markup);

    [LibraryImport(Library, EntryPoint = "gtk_label_set_line_wrap")]
    public static partial void LabelSetLineWrap(nint label, int wrap);

    [LibraryImport(Library, EntryPoint = "gtk_label_set_xalign")]
    public static partial void LabelSetXAlign(nint label, float align);

    [LibraryImport(Library, EntryPoint = "gtk_button_new_with_label", StringMarshalling = StringMarshalling.Utf8)]
    public static partial nint ButtonNew(string text);

    [LibraryImport(Library, EntryPoint = "gtk_button_set_label", StringMarshalling = StringMarshalling.Utf8)]
    public static partial void ButtonSetLabel(nint button, string text);

    [LibraryImport(Library, EntryPoint = "gtk_list_box_new")]
    public static partial nint ListBoxNew();

    [LibraryImport(Library, EntryPoint = "gtk_list_box_insert")]
    public static partial void ListBoxInsert(nint list, nint child, int position);

    [LibraryImport(Library, EntryPoint = "gtk_list_box_get_row_at_index")]
    public static partial nint ListBoxGetRow(nint list, int index);

    [LibraryImport(Library, EntryPoint = "gtk_list_box_get_selected_row")]
    public static partial nint ListBoxGetSelected(nint list);

    [LibraryImport(Library, EntryPoint = "gtk_list_box_row_get_index")]
    public static partial int ListBoxRowGetIndex(nint row);

    [LibraryImport(Library, EntryPoint = "gtk_scrolled_window_new")]
    public static partial nint ScrolledWindowNew(nint horizontal, nint vertical);

    [LibraryImport(Library, EntryPoint = "gtk_scrolled_window_set_policy")]
    public static partial void ScrolledWindowSetPolicy(nint window, int horizontal, int vertical);

    [LibraryImport(Library, EntryPoint = "gtk_scrolled_window_set_min_content_height")]
    public static partial void ScrolledWindowSetMinHeight(nint window, int height);

    [LibraryImport(Library, EntryPoint = "gtk_widget_show_all")]
    public static partial void WidgetShowAll(nint widget);

    [LibraryImport(Library, EntryPoint = "gtk_widget_set_visible")]
    public static partial void WidgetSetVisible(nint widget, int visible);

    [LibraryImport(Library, EntryPoint = "gtk_widget_hide")]
    public static partial void WidgetHide(nint widget);

    [LibraryImport(Library, EntryPoint = "gtk_widget_destroy")]
    public static partial void WidgetDestroy(nint widget);

    [LibraryImport(Library, EntryPoint = "gtk_widget_get_mapped")]
    public static partial int WidgetGetMapped(nint widget);

    [LibraryImport(Library, EntryPoint = "gtk_widget_set_sensitive")]
    public static partial void WidgetSetSensitive(nint widget, int sensitive);

    [LibraryImport(Library, EntryPoint = "gtk_widget_set_halign")]
    public static partial void WidgetSetHAlign(nint widget, int align);

    [LibraryImport(Library, EntryPoint = "gtk_widget_set_size_request")]
    public static partial void WidgetSetSizeRequest(nint widget, int width, int height);

    [LibraryImport(Library, EntryPoint = "gtk_message_dialog_new", StringMarshalling = StringMarshalling.Utf8)]
    public static partial nint MessageDialogNew(nint parent, int flags, int type, int buttons, string format, string argument);

    [LibraryImport(Library, EntryPoint = "gtk_dialog_run")]
    public static partial int DialogRun(nint dialog);

    [LibraryImport(Library, EntryPoint = "gtk_file_chooser_native_new", StringMarshalling = StringMarshalling.Utf8)]
    public static partial nint FileChooserNew(string title, nint parent, int action, string accept, string cancel);

    [LibraryImport(Library, EntryPoint = "gtk_file_chooser_get_filename")]
    public static partial nint FileChooserGetName(nint chooser);

    [LibraryImport(Library, EntryPoint = "gtk_native_dialog_run")]
    public static partial int NativeDialogRun(nint dialog);

    [LibraryImport(GObject, EntryPoint = "g_object_unref")]
    public static partial void Unref(nint thing);

    [LibraryImport(GObject, EntryPoint = "g_signal_connect_data", StringMarshalling = StringMarshalling.Utf8)]
    public static partial ulong SignalConnect(nint instance, string signal, void* handler, nint data, nint destroy, int flags);

    [LibraryImport(GLib, EntryPoint = "g_idle_add")]
    public static partial uint IdleAdd(delegate* unmanaged<nint, int> work, nint data);

    [LibraryImport(GLib, EntryPoint = "g_free")]
    public static partial void Free(nint memory);

    [LibraryImport(GLib, EntryPoint = "g_set_prgname", StringMarshalling = StringMarshalling.Utf8)]
    public static partial void SetProgramName(string name);
}

/// <summary>Pantalla y teclado, de la capa de dibujo de GTK.</summary>
internal static unsafe partial class Gdk
{
    private const string Library = "libgdk-3.so.0";

    [StructLayout(LayoutKind.Sequential)]
    public struct Rectangle
    {
        public int X;
        public int Y;
        public int Width;
        public int Height;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct KeymapKey
    {
        public uint Code;
        public int Group;
        public int Level;
    }

    [LibraryImport(Library, EntryPoint = "gdk_display_get_default")]
    public static partial nint DisplayGetDefault();

    [LibraryImport(Library, EntryPoint = "gdk_display_get_primary_monitor")]
    public static partial nint DisplayGetPrimaryMonitor(nint display);

    [LibraryImport(Library, EntryPoint = "gdk_display_get_monitor")]
    public static partial nint DisplayGetMonitor(nint display, int index);

    [LibraryImport(Library, EntryPoint = "gdk_monitor_get_workarea")]
    public static partial void MonitorGetWorkArea(nint monitor, out Rectangle area);

    [LibraryImport(Library, EntryPoint = "gdk_keymap_get_for_display")]
    public static partial nint KeymapGet(nint display);

    [LibraryImport(Library, EntryPoint = "gdk_keymap_get_entries_for_keyval")]
    public static partial int KeymapGetEntries(nint keymap, uint keysym, KeymapKey** keys, out int count);
}
