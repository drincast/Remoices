using System.Buffers;
using System.Text;
using RemoteDevices.Agent.Core.Clipboard;
using RemoteDevices.Agent.Linux.Native;
using RemoteDevices.Link.Messages.Clipboard;

namespace RemoteDevices.Agent.Linux.Clipboard;

/// <summary>
/// El portapapeles de un escritorio X11. Ahí lo copiado no se guarda en ningún sitio: lo entrega el programa donde se copió, cada
/// vez que otro lo pide. Por eso este sigue atendiendo lo que puso aunque ya no haya nadie conectado.
/// </summary>
internal sealed unsafe class X11Clipboard : IClipboardDevice, IDisposable
{
    // El doble de lo que cabe en un mensaje, para que al arreglar los saltos de línea uno demasiado largo no parezca corto.
    private const int MostBytes = (2 * ClipboardText.MaximumBytes) + 4;
    private const nuint Now = 0;

    private readonly string? _name;
    private readonly Wakeup _wakeup = new();
    private readonly Lock _gate = new();
    private Thread? _thread;
    private string? _pending;
    private volatile bool _isWatching;
    private volatile bool _isClosing;

    /// <param name="display">Qué servidor X, o null para el de esta sesión.</param>
    public X11Clipboard(string? display = null) => _name = display;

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
        _wakeup.Set();
        _thread?.Join();
        _wakeup.Dispose();
    }

    private void Wake(bool start)
    {
        lock (_gate)
        {
            if (start && _thread is null)
            {
                _thread = new Thread(Run) { IsBackground = true, Name = "X11 clipboard" };
                _thread.Start();
            }
        }

        _wakeup.Set();
    }

    private void Run()
    {
        try
        {
            using XConnection x = XConnection.Open(_name);
            new Attendant(this, x).Run();
        }
        catch (Exception error) when (error is InvalidOperationException or DllNotFoundException)
        {
            State = ClipboardState.Unavailable;
            StateChanged?.Invoke();
        }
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

    /// <summary>Lo que hace el hilo del portapapeles.</summary>
    private sealed class Attendant
    {
        private readonly X11Clipboard _clipboard;
        private readonly XConnection _x;
        private readonly nuint _window;
        private readonly int _ownerChanged;
        private readonly nuint _selection;
        private readonly nuint _targets;
        private readonly nuint _utf8;
        private readonly nuint _inParts;
        private readonly nuint _atom;
        private readonly nuint _oldText;
        private readonly nuint[] _textTargets;
        private readonly nuint[] _places;
        private bool _isWatching;
        private string? _owned;
        private int _asked;
        private ArrayBufferWriter<byte>? _parts;

        public Attendant(X11Clipboard clipboard, XConnection x)
        {
            (_clipboard, _x) = (clipboard, x);
            if (XExtensions.FixesQueryExtension(x.Display, out _ownerChanged, out _) == 0)
            {
                throw new InvalidOperationException("Este servidor X no avisa cuando se copia algo.");
            }

            _window = XSelections.CreateWindow(x.Display, x.Root, 0, 0, 1, 1, 0, 0, 0);
            X11.SelectInput(x.Display, _window, XSelections.PropertyChangeMask);
            _selection = Atom("CLIPBOARD");
            _targets = Atom("TARGETS");
            _utf8 = Atom("UTF8_STRING");
            _inParts = Atom("INCR");
            _atom = Atom("ATOM");
            _oldText = Atom("STRING"); // no tiene más letras que las de Europa occidental
            _textTargets = [_utf8, Atom("text/plain;charset=utf-8"), Atom("text/plain"), _oldText];

            // Una distinta cada vez: el resto de una entrega que se dejó a medias no se mezcla con la siguiente.
            _places = [.. Enumerable.Range(0, 4).Select(number => Atom($"REMOTEDEVICES_{number}"))];
        }

        private nint Display => _x.Display;

        private nuint Place => _places[_asked % _places.Length];

        public void Run()
        {
            while (!_clipboard._isClosing)
            {
                if (_isWatching != _clipboard._isWatching)
                {
                    _isWatching = !_isWatching;
                    _parts = null;
                    XExtensions.FixesSelectSelectionInput(Display, _window, _selection, _isWatching ? XSelections.OwnerChangeMask : 0);
                }

                if (_clipboard.TakePending() is { } text)
                {
                    _owned = text;
                    _parts = null;
                    _ = XSelections.SetOwner(Display, _selection, _window, Now);
                }

                while (X11.Pending(Display) > 0)
                {
                    X11.Event found;
                    X11.NextEvent(Display, &found);
                    Handle(&found);
                }

                X11.Flush(Display);
                _x.Wait(_clipboard._wakeup);
            }
        }

        private nuint Atom(string name) => XSelections.Atom(Display, name, 0);

        private void Handle(X11.Event* found)
        {
            if (found->Type == _ownerChanged)
            {
                var change = (XSelections.OwnerEvent*)found;
                _parts = null;
                if (_isWatching && change->Owner != 0 && change->Owner != _window)
                {
                    _asked++;
                    XSelections.Convert(Display, _selection, _utf8, Place, _window, change->Time);
                }

                return;
            }

            switch (found->Type)
            {
                case XSelections.SelectionNotify:
                    // Quien copió una imagen contesta sin propiedad, porque no tiene texto que dar.
                    if (((XSelections.NotifyEvent*)found)->Property == Place && Read(out nuint type) is { } whole)
                    {
                        if (type == _inParts)
                        {
                            _parts = new ArrayBufferWriter<byte>();
                        }
                        else
                        {
                            Finish(whole);
                        }
                    }

                    break;
                case XSelections.PropertyNotify:
                    var property = (XSelections.PropertyEvent*)found;
                    if (_parts is not null && property->Property == Place && property->State == XSelections.PropertyNewValue)
                    {
                        Join(Read(out _));
                    }

                    break;
                case XSelections.SelectionRequest:
                    Answer((XSelections.RequestEvent*)found);
                    break;
                case XSelections.SelectionClear:
                    _owned = null;
                    break;
            }
        }

        private void Join(byte[]? part)
        {
            if (part is { Length: > 0 })
            {
                // Se sigue recogiendo para que quien lo da termine, pero sin guardar más.
                if (_parts!.WrittenCount <= MostBytes)
                {
                    _parts.Write(part);
                }

                return;
            }

            byte[] whole = _parts!.WrittenSpan.ToArray();
            _parts = null;
            if (part is not null)
            {
                Finish(whole);
            }
        }

        private void Finish(byte[] whole)
        {
            if (_isWatching)
            {
                _clipboard.Copied?.Invoke(Encoding.UTF8.GetString(whole.AsSpan(0, Math.Min(whole.Length, MostBytes))));
            }
        }

        /// <summary>Lee lo que dejaron en la ventana y lo quita, que es la señal para que manden la parte que sigue.</summary>
        private byte[]? Read(out nuint type)
        {
            if (XSelections.GetProperty(
                    Display, _window, Place, 0, (MostBytes / 4) + 1, 1, 0, out type, out int format, out nuint count, out nuint left, out nint data) != 0)
            {
                return null;
            }

            byte[]? content = type == _inParts ? [] : type == _utf8 && format == 8 ? new ReadOnlySpan<byte>((void*)data, (int)count).ToArray() : null;
            if (left > 0)
            {
                // No cupo, así que no se quitó sola.
                XSelections.DeleteProperty(Display, _window, Place);
            }

            if (data != 0)
            {
                X11.Free(data);
            }

            return content;
        }

        private void Answer(XSelections.RequestEvent* request)
        {
            // Los programas muy viejos no dicen dónde dejarlo.
            nuint property = request->Property == 0 ? request->Target : request->Property;
            bool given = false;
            if (_owned is not null && request->Selection == _selection && request->Target == _targets)
            {
                fixed (nuint* all = (nuint[])[_targets, .. _textTargets])
                {
                    XSelections.ChangeProperty(
                        Display, request->Requestor, property, _atom, 32, XSelections.PropertyReplace, all, _textTargets.Length + 1);
                }

                given = true;
            }
            else if (_owned is not null && request->Selection == _selection && _textTargets.Contains(request->Target))
            {
                byte[] text = (request->Target == _oldText ? Encoding.Latin1 : Encoding.UTF8).GetBytes(_owned);
                given = text.Length < Largest();
                if (given)
                {
                    fixed (byte* data = text)
                    {
                        XSelections.ChangeProperty(
                            Display, request->Requestor, property, request->Target, 8, XSelections.PropertyReplace, data, text.Length);
                    }
                }
            }

            X11.Event answer = default;
            answer.Type = XSelections.SelectionNotify;
            var notify = (XSelections.NotifyEvent*)&answer;
            notify->Requestor = request->Requestor;
            notify->Selection = request->Selection;
            notify->Target = request->Target;
            notify->Property = given ? property : 0;
            notify->Time = request->Time;
            XSelections.SendEvent(Display, request->Requestor, 0, 0, &answer);
        }

        /// <summary>En bytes. Los servidores de hoy admiten 16 MB de una vez.</summary>
        private nint Largest()
        {
            nint largest = XSelections.LargestLongRequest(Display);
            return ((largest == 0 ? XSelections.LargestRequest(Display) : largest) * 4) - 100;
        }
    }
}
