using System.Runtime.InteropServices;
using RemoteDevices.Agent.Core;
using RemoteDevices.Agent.Linux.Native;

namespace RemoteDevices.Agent.Linux.Ui;

/// <summary>
/// Ventana del agente hecha con GTK 3. Todo lo que toca la ventana pasa por su hilo: los demás dejan el encargo en una
/// fila y piden a GTK que la atienda.
/// </summary>
public sealed unsafe class GtkAgentWindow : IAgentWindow
{
    private const int Space = 8;

    private static readonly TimeSpan NoticeTimeout = TimeSpan.FromSeconds(3);

    // GTK llama a funciones sin objeto; solo hay una ventana por programa.
    private static GtkAgentWindow? s_current;

    private readonly nint _window;
    private readonly nint _machine;
    private readonly nint _status;
    private readonly nint _cutMain;
    private readonly nint _files;
    private readonly nint _code;
    private readonly nint _pairingHelp;
    private readonly nint _pairing;
    private readonly nint _peers;
    private readonly nint _history;
    private readonly nint _problem;
    private readonly nint _notice;
    private readonly nint _noticeText;
    private readonly nint _sendFile;
    private IAgentActions? _actions;
    private IReadOnlyList<PeerRow> _peerRows = [];
    private IReadOnlyList<string> _historyRows = [];
    private ManualResetEventSlim? _noticeMapped;

    /// <summary>Se crea y se usa en el mismo hilo que luego llama a <see cref="Run"/>.</summary>
    /// <exception cref="InvalidOperationException">No hay escritorio donde mostrar la ventana.</exception>
    public GtkAgentWindow()
    {
        if (Interlocked.CompareExchange(ref s_current, this, null) is not null)
        {
            throw new InvalidOperationException("Ya hay una ventana del agente.");
        }

        XConnection.Prepare();
        Gtk.SetProgramName("remotedevices-agent");
        if (Gtk.InitCheck(0, 0) == 0)
        {
            throw new InvalidOperationException("No hay un escritorio abierto donde mostrar la ventana.");
        }

        _window = Gtk.WindowNew(Gtk.WindowToplevel);
        Gtk.WindowSetTitle(_window, AgentText.WindowTitle);
        Gtk.WindowSetDefaultSize(_window, 560, 620);
        Gtk.ContainerSetBorderWidth(_window, 14);
        nint page = Gtk.BoxNew(Gtk.OrientationVertical, Space);
        Gtk.ContainerAdd(_window, page);

        _machine = Label(page);
        nint row = Gtk.BoxNew(Gtk.OrientationHorizontal, Space);
        Gtk.BoxPackStart(page, row, 0, 0, 0);
        _status = Label(row, expand: true);
        _cutMain = Button(row, AgentText.Cut, &OnCut);
        Gtk.WidgetSetSensitive(_cutMain, 0);
        _files = Label(page);
        _pairingHelp = Label(page);
        _code = Label(page);
        _pairing = Button(page, AgentText.ShowCode, &OnPairing);
        Heading(page, AgentText.PeersTitle);
        _peers = List(page, 90, expand: false);
        Button(page, AgentText.Forget, &OnForget);
        Heading(page, AgentText.HistoryTitle);
        _history = List(page, 120, expand: true);
        _problem = Label(page);
        Gtk.SignalConnect(_window, "destroy", (delegate* unmanaged<nint, nint, void>)&OnDestroy, 0, 0, 0);

        _notice = Gtk.WindowNew(Gtk.WindowToplevel);
        Gtk.WindowSetTitle(_notice, AgentText.NoticeTitle);
        Gtk.WindowSetKeepAbove(_notice, 1);
        Gtk.WindowStick(_notice);
        Gtk.WindowSetAcceptFocus(_notice, 0);
        Gtk.WindowSetSkipTaskbar(_notice, 1);
        Gtk.WindowSetResizable(_notice, 0);
        Gtk.WindowSetDecorated(_notice, 0); // sin botones para minimizarla: el aviso no se puede esconder
        Gtk.ContainerSetBorderWidth(_notice, 6);
        nint bar = Gtk.BoxNew(Gtk.OrientationHorizontal, 12);
        Gtk.ContainerAdd(_notice, bar);
        _noticeText = Label(bar, expand: true);
        _sendFile = Button(bar, AgentText.SendFile, &OnSendFile);
        Button(bar, AgentText.Cut, &OnCut);
        Gtk.SignalConnect(_notice, "delete-event", (delegate* unmanaged<nint, nint, nint, int>)&OnNoticeClosing, 0, 0, 0);
        Gtk.SignalConnect(_notice, "map-event", (delegate* unmanaged<nint, nint, nint, int>)&OnNoticeMapped, 0, 0, 0);
    }

    /// <summary>Mensaje suelto, para cuando la ventana no llega a abrirse.</summary>
    public static void ShowProblem(string text)
    {
        Console.Error.WriteLine(text);
        if (Gtk.InitCheck(0, 0) != 0)
        {
            nint dialog = Gtk.MessageDialogNew(0, 0, 3, 2, "%s", text);
            Gtk.DialogRun(dialog);
            Gtk.WidgetDestroy(dialog);
        }
    }

    public void Run(IAgentActions actions)
    {
        _actions = actions;
        Gtk.WidgetShowAll(_window);
        Gtk.WidgetHide(_code);
        Gtk.WidgetHide(_files);
        Gtk.WidgetHide(_problem);
        Gtk.Main();
    }

    public void Close() => GtkThread.Post(() => Gtk.WidgetDestroy(_window));

    public void Update(AgentView view) => GtkThread.Post(() =>
    {
        ArgumentNullException.ThrowIfNull(view);
        Bold(_machine, view.Machine);
        Gtk.LabelSetText(_status, view.Status);
        Gtk.LabelSetText(_files, view.Files);
        Gtk.WidgetSetVisible(_files, view.Files.Length > 0 ? 1 : 0);
        Gtk.LabelSetMarkup(_code, $"<span size=\"xx-large\" weight=\"bold\">{view.Code}</span>");
        Gtk.WidgetSetVisible(_code, view.Code.Length > 0 ? 1 : 0);
        Gtk.LabelSetText(_pairingHelp, view.PairingHelp);
        Gtk.ButtonSetLabel(_pairing, view.PairingButton);
        Bold(_problem, view.Problem);
        Gtk.WidgetSetVisible(_problem, view.Problem.Length > 0 ? 1 : 0);
        if (!view.Peers.SequenceEqual(_peerRows))
        {
            _peerRows = view.Peers;
            Fill(_peers, view.Peers.Select(p => p.Text));
        }

        if (!view.History.SequenceEqual(_historyRows))
        {
            _historyRows = view.History;
            Fill(_history, view.History);
        }
    });

    public bool Show(string peerName)
    {
        using var mapped = new ManualResetEventSlim();
        GtkThread.Post(() =>
        {
            _noticeMapped = mapped;
            Bold(_noticeText, AgentText.Notice(peerName));
            Gtk.WidgetSetSensitive(_cutMain, 1);
            PlaceNotice();
            Gtk.WidgetShowAll(_notice);
            if (Gtk.WidgetGetMapped(_notice) != 0)
            {
                // Ya estaba en pantalla: no habrá otro aviso de que apareció.
                mapped.Set();
            }
        });
        bool visible = mapped.Wait(NoticeTimeout);
        GtkThread.Post(() => _noticeMapped = null);
        return visible;
    }

    public void Hide() => GtkThread.Post(() =>
    {
        Gtk.WidgetHide(_notice);
        Gtk.WidgetSetSensitive(_cutMain, 0);
    });

    public void Dispose() => s_current = null;

    [UnmanagedCallersOnly]
    private static void OnPairing(nint widget, nint data) => Guard(static w => w._actions?.TogglePairing());

    [UnmanagedCallersOnly]
    private static void OnCut(nint widget, nint data) => Guard(static w => w._actions?.Cut());

    [UnmanagedCallersOnly]
    private static void OnSendFile(nint widget, nint data) => Guard(static w => w.AskFile());

    [UnmanagedCallersOnly]
    private static void OnForget(nint widget, nint data) => Guard(static w => w.ForgetSelected());

    [UnmanagedCallersOnly]
    private static void OnDestroy(nint widget, nint data) => Gtk.MainQuit();

    [UnmanagedCallersOnly]
    private static int OnNoticeClosing(nint widget, nint @event, nint data)
    {
        // Cerrar el aviso también corta: no puede haber conexión sin aviso.
        Guard(static w => w._actions?.Cut());
        return 1;
    }

    [UnmanagedCallersOnly]
    private static int OnNoticeMapped(nint widget, nint @event, nint data)
    {
        Guard(static w => w._noticeMapped?.Set());
        return 0;
    }

    private static void Guard(Action<GtkAgentWindow> work)
    {
        try
        {
            if (s_current is { } current)
            {
                work(current);
            }
        }
        catch (Exception error)
        {
            // Una excepción no puede cruzar a GTK.
            Environment.FailFast("Falló la ventana del agente.", error);
        }
    }

    private static nint Label(nint box, bool expand = false)
    {
        nint label = Gtk.LabelNew(string.Empty);
        Gtk.LabelSetLineWrap(label, 1);
        Gtk.LabelSetXAlign(label, 0);
        Gtk.BoxPackStart(box, label, expand ? 1 : 0, 1, 0);
        return label;
    }

    private static void Heading(nint box, string text) => Bold(Label(box), text);

    // El texto puede traer el nombre que puso otro PC: se limpia para que no se lea como formato.
    private static void Bold(nint label, string text) =>
        Gtk.LabelSetMarkup(label, $"<b>{System.Security.SecurityElement.Escape(text)}</b>");

    private static nint Button(nint box, string text, delegate* unmanaged<nint, nint, void> pressed)
    {
        nint button = Gtk.ButtonNew(text);
        Gtk.WidgetSetHAlign(button, Gtk.AlignStart);
        Gtk.BoxPackStart(box, button, 0, 0, 0);
        Gtk.SignalConnect(button, "clicked", pressed, 0, 0, 0);
        return button;
    }

    private static nint List(nint box, int height, bool expand)
    {
        nint scroll = Gtk.ScrolledWindowNew(0, 0);
        Gtk.ScrolledWindowSetPolicy(scroll, Gtk.PolicyAutomatic, Gtk.PolicyAutomatic);
        Gtk.ScrolledWindowSetMinHeight(scroll, height);
        nint list = Gtk.ListBoxNew();
        Gtk.ContainerAdd(scroll, list);
        Gtk.BoxPackStart(box, scroll, expand ? 1 : 0, 1, 0);
        return list;
    }

    private static void Fill(nint list, IEnumerable<string> rows)
    {
        while (Gtk.ListBoxGetRow(list, 0) is not 0 and var row)
        {
            Gtk.WidgetDestroy(row);
        }

        foreach (string text in rows)
        {
            nint label = Gtk.LabelNew(text);
            Gtk.LabelSetXAlign(label, 0);
            Gtk.ListBoxInsert(list, label, -1);
        }

        Gtk.WidgetShowAll(list);
    }

    private void ForgetSelected()
    {
        nint row = Gtk.ListBoxGetSelected(_peers);
        int index = row == 0 ? -1 : Gtk.ListBoxRowGetIndex(row);
        if (index >= 0 && index < _peerRows.Count)
        {
            _actions?.Forget(_peerRows[index].Id);
        }
    }

    private void AskFile()
    {
        // Una sola pregunta a la vez.
        Gtk.WidgetSetSensitive(_sendFile, 0);
        try
        {
            if (FilePicker.Ask() is { } path)
            {
                _actions?.SendFile(path);
            }
        }
        finally
        {
            Gtk.WidgetSetSensitive(_sendFile, 1);
        }
    }

    private void PlaceNotice()
    {
        // En Wayland es el escritorio quien coloca las ventanas; allí él pone además su propia señal.
        nint display = Gdk.DisplayGetDefault();
        nint monitor = Gdk.DisplayGetPrimaryMonitor(display);
        Gdk.MonitorGetWorkArea(monitor == 0 ? Gdk.DisplayGetMonitor(display, 0) : monitor, out Gdk.Rectangle area);
        const int width = 560;
        Gtk.WidgetSetSizeRequest(_notice, Math.Min(width, area.Width), -1);
        Gtk.WindowMove(_notice, area.X + Math.Max(0, (area.Width - width) / 2), area.Y);
    }
}
