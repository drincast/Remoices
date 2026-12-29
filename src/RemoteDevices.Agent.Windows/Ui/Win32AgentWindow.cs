using System.Collections.Concurrent;
using System.ComponentModel;
using System.Runtime.InteropServices;
using RemoteDevices.Agent.Core;
using RemoteDevices.Agent.Windows.Native;

namespace RemoteDevices.Agent.Windows.Ui;

/// <summary>
/// Ventana del agente hecha con los controles de Windows. Todo lo que toca la ventana pasa por su hilo: los demás dejan
/// el encargo en una fila y la despiertan con un mensaje.
/// </summary>
public sealed unsafe class Win32AgentWindow : IAgentWindow
{
    private const uint WmRun = User32.WmApp + 1;
    private const int PairingId = 101;
    private const int ForgetId = 102;
    private const int CutId = 103;
    private const int CutMainId = 104;
    private const int SendFileId = 105;

    private const string MainClass = "RemoteDevicesAgent";
    private const string NoticeClass = "RemoteDevicesNotice";

    private static readonly TimeSpan NoticeTimeout = TimeSpan.FromSeconds(3);

    // Windows llama a una función sin objeto; solo hay una ventana por programa.
    private static Win32AgentWindow? s_current;

    private readonly ConcurrentQueue<Action> _work = new();
    private readonly nint _window;
    private readonly nint _machine;
    private readonly nint _status;
    private readonly nint _cutMain;
    private readonly nint _files;
    private readonly nint _code;
    private readonly nint _pairingHelp;
    private readonly nint _pairing;
    private readonly nint _peersTitle;
    private readonly nint _peers;
    private readonly nint _forget;
    private readonly nint _historyTitle;
    private readonly nint _history;
    private readonly nint _problem;
    private readonly nint _notice;
    private readonly nint _noticeText;
    private readonly nint _noticeCut;
    private readonly nint _sendFile;
    private Fonts _fonts;
    private uint _dpi;
    private IAgentActions? _actions;
    private IReadOnlyList<PeerRow> _peerRows = [];
    private IReadOnlyList<string> _historyRows = [];
    private bool _hasCode;

    /// <summary>Se crea y se usa en el mismo hilo que luego llama a <see cref="Run"/>.</summary>
    public Win32AgentWindow()
    {
        if (Interlocked.CompareExchange(ref s_current, this, null) is not null)
        {
            throw new InvalidOperationException("Ya hay una ventana del agente.");
        }

        // Sin esto Windows estira la ventana y también miente sobre el tamaño de la pantalla al capturarla.
        User32.SetProcessDpiAwarenessContext(-4);
        _dpi = User32.GetDpiForSystem();
        _fonts = new Fonts(_dpi);
        Register(MainClass);
        Register(NoticeClass);

        _window = User32.CreateWindowEx(
            0, MainClass, AgentText.WindowTitle, User32.WsOverlappedWindow,
            unchecked((int)0x80000000), 0, Scale(560), Scale(670), 0, 0, Kernel32.GetModuleHandle(0), 0);
        _machine = Child("STATIC", 0, 0);
        _status = Child("STATIC", 0, 0);
        _cutMain = Child("BUTTON", CutMainId, User32.WsTabStop, AgentText.Cut);
        _files = Child("STATIC", 0, 0);
        _code = Child("STATIC", 0, 0);
        _pairingHelp = Child("STATIC", 0, 0);
        _pairing = Child("BUTTON", PairingId, User32.WsTabStop, AgentText.ShowCode);
        _peersTitle = Child("STATIC", 0, 0, AgentText.PeersTitle);
        _peers = List();
        _forget = Child("BUTTON", ForgetId, User32.WsTabStop, AgentText.Forget);
        _historyTitle = Child("STATIC", 0, 0, AgentText.HistoryTitle);
        _history = List();
        _problem = Child("STATIC", 0, 0);

        _notice = User32.CreateWindowEx(
            User32.WsExTopmost | User32.WsExToolWindow | User32.WsExNoActivate, NoticeClass, AgentText.NoticeTitle,
            User32.WsPopup | User32.WsBorder, 0, 0, 10, 10, 0, 0, Kernel32.GetModuleHandle(0), 0);
        _noticeText = Child("STATIC", 0, 0, parent: _notice);
        _sendFile = Child("BUTTON", SendFileId, 0, AgentText.SendFile, _notice);
        _noticeCut = Child("BUTTON", CutId, 0, AgentText.Cut, _notice);
        if (_window == 0 || _notice == 0 || _noticeCut == 0)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "No se pudo crear la ventana del agente.");
        }

        User32.EnableWindow(_cutMain, 0);
        ApplyFonts();
        Arrange();
    }

    /// <summary>Mensaje suelto, para cuando la ventana no llega a abrirse.</summary>
    public static void ShowProblem(string text) => User32.MessageBox(0, text, AgentText.WindowTitle, 0x10);

    public void Run(IAgentActions actions)
    {
        _actions = actions;
        User32.ShowWindow(_window, User32.SwShow);
        while (User32.GetMessage(out Msg message, 0, 0, 0) > 0)
        {
            if (User32.IsDialogMessage(_window, message) == 0)
            {
                User32.TranslateMessage(message);
                User32.DispatchMessage(message);
            }
        }
    }

    public void Close() => Post(() => User32.DestroyWindow(_window));

    public void Update(AgentView view) => Post(() =>
    {
        ArgumentNullException.ThrowIfNull(view);
        User32.SetWindowText(_machine, view.Machine);
        User32.SetWindowText(_status, view.Status);
        User32.SetWindowText(_files, view.Files);
        User32.SetWindowText(_code, view.Code);
        User32.SetWindowText(_pairingHelp, view.PairingHelp);
        User32.SetWindowText(_pairing, view.PairingButton);
        User32.SetWindowText(_problem, view.Problem);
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

        if (view.Code.Length > 0 != _hasCode)
        {
            _hasCode = !_hasCode;
            Arrange();
        }
    });

    public bool Show(string peerName)
    {
        using var shown = new ManualResetEventSlim();
        bool visible = false;
        Post(() =>
        {
            User32.SetWindowText(_noticeText, AgentText.Notice(peerName));
            PlaceNotice();
            visible = User32.IsWindowVisible(_notice) != 0;
            User32.EnableWindow(_cutMain, 1);
            shown.Set();
        });
        return shown.Wait(NoticeTimeout) && visible;
    }

    public void Hide() => Post(() =>
    {
        User32.ShowWindow(_notice, User32.SwHide);
        User32.EnableWindow(_cutMain, 0);
    });

    public void Dispose()
    {
        _fonts.Dispose();
        s_current = null;
    }

    [UnmanagedCallersOnly]
    private static nint Procedure(nint window, uint message, nint wParam, nint lParam)
    {
        try
        {
            if (s_current is { } current && current._notice != 0 && current.Handle(window, message, wParam, lParam))
            {
                return 0;
            }
        }
        catch (Exception error)
        {
            // Una excepción no puede cruzar a Windows.
            Environment.FailFast("Falló la ventana del agente.", error);
        }

        return User32.DefWindowProc(window, message, wParam, lParam);
    }

    private static void Register(string name)
    {
        fixed (char* text = name)
        {
            var windowClass = new WindowClass
            {
                Size = (uint)sizeof(WindowClass),
                Procedure = &Procedure,
                Instance = Kernel32.GetModuleHandle(0),
                Cursor = User32.LoadCursor(0, 32512),
                Background = 16, // COLOR_BTNFACE + 1
                ClassName = text,
            };
            if (User32.RegisterClassEx(windowClass) == 0)
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError());
            }
        }
    }

    private bool Handle(nint window, uint message, nint wParam, nint lParam)
    {
        switch (message)
        {
            case WmRun:
                while (_work.TryDequeue(out Action? work))
                {
                    work();
                }

                return true;
            case User32.WmCommand when (wParam >> 16) == 0:
                Press((int)(wParam & 0xFFFF));
                return true;
            case User32.WmSize when window == _window:
                Arrange();
                return true;
            case User32.WmDpiChanged when window == _window:
                _dpi = (uint)(wParam & 0xFFFF);
                Fonts old = _fonts;
                _fonts = new Fonts(_dpi);
                ApplyFonts();
                old.Dispose();
                Rect* suggested = (Rect*)lParam;
                User32.SetWindowPos(
                    window, 0, suggested->Left, suggested->Top, suggested->Width, suggested->Height,
                    User32.SwpNoZOrder | User32.SwpNoActivate);
                Arrange();
                return true;
            case User32.WmClose when window == _notice:
                // Cerrar el aviso con el teclado también corta: no puede haber conexión sin aviso.
                _actions?.Cut();
                return true;
            case User32.WmClose:
                User32.DestroyWindow(_window);
                return true;
            case User32.WmDestroy when window == _window:
                User32.PostQuitMessage(0);
                return true;
            default:
                return false;
        }
    }

    private void Press(int id)
    {
        switch (id)
        {
            case PairingId:
                _actions?.TogglePairing();
                break;
            case ForgetId:
                int selected = (int)User32.SendMessage(_peers, User32.LbGetCurSel, 0, 0);
                if (selected >= 0 && selected < _peerRows.Count)
                {
                    _actions?.Forget(_peerRows[selected].Id);
                }

                break;
            case CutId or CutMainId:
                _actions?.Cut();
                break;
            case SendFileId:
                AskFile();
                break;
        }
    }

    private void AskFile()
    {
        // Una sola pregunta a la vez.
        User32.EnableWindow(_sendFile, 0);
        string? path = FilePicker.Ask();
        User32.EnableWindow(_sendFile, 1);
        if (path is not null)
        {
            _actions?.SendFile(path);
        }
    }

    private void Post(Action work)
    {
        _work.Enqueue(work);
        User32.PostMessage(_window, WmRun, 0, 0);
    }

    private void Arrange()
    {
        User32.GetClientRect(_window, out Rect client);
        int margin = Scale(14);
        int gap = Scale(8);
        int line = Scale(20);
        int button = Scale(28);
        int width = Math.Max(0, client.Width - (2 * margin));
        int cut = Scale(90);
        int y = margin;
        Place(_machine, y, line, width);
        y += line + gap;
        Move(_status, margin, y + Scale(4), width - cut - gap, line * 2);
        Move(_cutMain, margin + width - cut, y, cut, button);
        y += (line * 2) + gap;
        Place(_files, y, line * 2, width);
        y += (line * 2) + gap;
        Place(_pairingHelp, y, line * 3, width);
        y += (line * 3) + gap;
        int code = _hasCode ? Scale(46) : 0;
        Place(_code, y, code, width);
        y += code;
        Move(_pairing, margin, y, Scale(180), button);
        y += button + (gap * 2);
        Place(_peersTitle, y, line, width);
        y += line;

        int left = client.Height - y - margin - button - line - (3 * gap) - (line * 2);
        int peers = Math.Max(line * 2, left * 2 / 5);
        Place(_peers, y, peers, width);
        y += peers + gap;
        Move(_forget, margin, y, Scale(180), button);
        y += button + gap;
        Place(_historyTitle, y, line, width);
        y += line;
        int history = Math.Max(line * 2, left - peers);
        Place(_history, y, history, width);
        y += history + gap;
        Place(_problem, y, line * 2, width);

        // Al mover unos controles sobre el sitio de otros quedan restos: se pinta todo de nuevo.
        User32.RedrawWindow(_window, 0, 0, User32.RdwInvalidate | User32.RdwErase | User32.RdwAllChildren);

        void Place(nint control, int top, int height, int across) => Move(control, margin, top, across, height);

        static void Move(nint control, int x, int top, int across, int height) =>
            User32.MoveWindow(control, x, top, Math.Max(0, across), height, 0);
    }

    /// <summary>Arriba y al centro de la pantalla, sin quitarle el foco a lo que la persona esté usando.</summary>
    private void PlaceNotice()
    {
        Rect area;
        User32.SystemParametersInfo(0x0030, 0, &area, 0);
        int width = Math.Min(Scale(560), area.Width);
        int height = Scale(44);
        int cut = Scale(90);
        int send = Scale(140);
        int margin = Scale(8);
        User32.MoveWindow(_noticeText, margin, Scale(12), width - cut - send - (4 * margin), Scale(22), 1);
        User32.MoveWindow(_sendFile, width - cut - send - (2 * margin), Scale(7), send, Scale(28), 1);
        User32.MoveWindow(_noticeCut, width - cut - margin, Scale(7), cut, Scale(28), 1);
        User32.SetWindowPos(
            _notice, User32.HwndTopmost, area.Left + ((area.Width - width) / 2), area.Top, width, height,
            User32.SwpNoActivate | User32.SwpShowWindow);
    }

    private void ApplyFonts()
    {
        foreach (nint control in (ReadOnlySpan<nint>)[_status, _files, _pairingHelp, _pairing, _cutMain, _peers, _forget, _history, _sendFile, _noticeCut])
        {
            User32.SendMessage(control, User32.WmSetFont, _fonts.Normal, 1);
        }

        foreach (nint control in (ReadOnlySpan<nint>)[_machine, _peersTitle, _historyTitle, _problem, _noticeText])
        {
            User32.SendMessage(control, User32.WmSetFont, _fonts.Bold, 1);
        }

        User32.SendMessage(_code, User32.WmSetFont, _fonts.Code, 1);
    }

    private nint Child(string type, int id, uint style, string text = "", nint parent = 0) => User32.CreateWindowEx(
        0, type, text, User32.WsChild | User32.WsVisible | style, 0, 0, 10, 10,
        parent == 0 ? _window : parent, id, Kernel32.GetModuleHandle(0), 0);

    private nint List() => User32.CreateWindowEx(
        User32.WsExClientEdge, "LISTBOX", string.Empty,
        User32.WsChild | User32.WsVisible | User32.WsVScroll | User32.WsTabStop | User32.LbsNoIntegralHeight | User32.LbsNotify,
        0, 0, 10, 10, _window, 0, Kernel32.GetModuleHandle(0), 0);

    private static void Fill(nint list, IEnumerable<string> rows)
    {
        User32.SendMessage(list, User32.LbResetContent, 0, 0);
        foreach (string row in rows)
        {
            User32.SendText(list, User32.LbAddString, 0, row);
        }
    }

    private int Scale(int size) => (int)(size * _dpi / 96);
}
