using RemoteDevices.Agent.Core.Clipboard;
using RemoteDevices.Agent.Windows.Native;
using RemoteDevices.Link.Messages.Clipboard;

namespace RemoteDevices.Agent.Windows.Clipboard;

/// <summary>
/// El portapapeles de Windows. Otro programa puede tenerlo ocupado un momento, así que se usa desde un hilo propio, que puede
/// esperar sin parar la ventana del agente.
/// </summary>
public sealed unsafe class WindowsClipboard : IClipboardDevice, IDisposable
{
    private const uint WmWork = User32.WmApp + 1;
    private const int MostChars = (2 * ClipboardText.MaximumBytes) + 4;
    private const int Attempts = 20;

    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(25);

    private readonly Lock _gate = new();
    private readonly ManualResetEventSlim _ready = new();
    private Thread? _thread;
    private nint _window;
    private string? _pending;
    private volatile bool _isWatching;
    private volatile bool _isClosing;

    public event Action<string>? Copied;

    public event Action? StateChanged;

    public ClipboardState State { get; private set; } = ClipboardState.Ready;

    public void Watch(bool isOn)
    {
        _isWatching = isOn;
        Wake(start: isOn);
    }

    public void Write(string text)
    {
        lock (_gate)
        {
            _pending = text;
        }

        Wake(start: true);
    }

    public void Dispose()
    {
        _isClosing = true;
        Wake(start: false);
        _thread?.Join();
        _ready.Dispose();
    }

    private void Wake(bool start)
    {
        lock (_gate)
        {
            if (_thread is null)
            {
                if (!start)
                {
                    return;
                }

                _thread = new Thread(Run) { IsBackground = true, Name = "Windows clipboard" };
                _thread.Start();
            }
        }

        _ready.Wait();
        User32.PostMessage(_window, WmWork, 0, 0);
    }

    private void Run()
    {
        _window = User32.CreateWindowEx(
            0, "STATIC", string.Empty, 0, 0, 0, 0, 0, ClipboardApi.MessageOnly, 0, Kernel32.GetModuleHandle(0), 0);
        _ready.Set();
        if (_window == 0)
        {
            State = ClipboardState.Unavailable;
            StateChanged?.Invoke();
            return;
        }

        bool isListening = false;
        while (!_isClosing && User32.GetMessage(out Msg message, 0, 0, 0) > 0)
        {
            if (isListening != _isWatching)
            {
                isListening = !isListening;
                _ = isListening ? ClipboardApi.AddClipboardFormatListener(_window) : ClipboardApi.RemoveClipboardFormatListener(_window);
            }

            if (TakePending() is { } text)
            {
                Put(text);
            }

            // Lo que pone el agente también avisa, pero no es nuevo.
            if (message.Message == ClipboardApi.WmClipboardUpdate && isListening && ClipboardApi.GetClipboardOwner() != _window && Take() is { } copied)
            {
                Copied?.Invoke(copied);
            }

            User32.DispatchMessage(message);
        }

        User32.DestroyWindow(_window);
    }

    private string? TakePending()
    {
        lock (_gate)
        {
            string? pending = _pending;
            _pending = null;
            return pending;
        }
    }

    private bool Open()
    {
        for (int attempt = 0; attempt < Attempts; attempt++)
        {
            if (ClipboardApi.OpenClipboard(_window) != 0)
            {
                return true;
            }

            Thread.Sleep(Pause);
        }

        return false;
    }

    /// <summary>Null si lo copiado no es texto, o si otro programa no suelta el portapapeles.</summary>
    private string? Take()
    {
        if (ClipboardApi.IsClipboardFormatAvailable(ClipboardApi.UnicodeText) == 0 || !Open())
        {
            return null;
        }

        try
        {
            nint memory = ClipboardApi.GetClipboardData(ClipboardApi.UnicodeText);
            void* data = memory == 0 ? null : ClipboardApi.GlobalLock(memory);
            if (data is null)
            {
                return null;
            }

            try
            {
                // El tamaño manda sobre el cero del final, que un programa mal hecho puede olvidar.
                int most = (int)Math.Min(ClipboardApi.GlobalSize(memory) / sizeof(char), MostChars);
                var text = new ReadOnlySpan<char>(data, most);
                int end = text.IndexOf('\0');
                return new string(end < 0 ? text : text[..end]);
            }
            finally
            {
                ClipboardApi.GlobalUnlock(memory);
            }
        }
        finally
        {
            ClipboardApi.CloseClipboard();
        }
    }

    private void Put(string text)
    {
        // El Bloc de notas de antes y muchos otros solo entienden los saltos de línea de Windows.
        string windows = text.Replace("\n", "\r\n", StringComparison.Ordinal);
        nint memory = ClipboardApi.GlobalAlloc(ClipboardApi.MoveableMemory, (nuint)((windows.Length + 1) * sizeof(char)));
        void* data = memory == 0 ? null : ClipboardApi.GlobalLock(memory);
        if (data is null)
        {
            return;
        }

        var target = new Span<char>(data, windows.Length + 1);
        windows.CopyTo(target);
        target[^1] = '\0';
        ClipboardApi.GlobalUnlock(memory);
        bool given = false;
        if (Open())
        {
            ClipboardApi.EmptyClipboard();
            given = ClipboardApi.SetClipboardData(ClipboardApi.UnicodeText, memory) != 0;
            ClipboardApi.CloseClipboard();
        }

        if (!given)
        {
            // Si Windows lo aceptó, ya es suyo.
            ClipboardApi.GlobalFree(memory);
        }
    }
}
