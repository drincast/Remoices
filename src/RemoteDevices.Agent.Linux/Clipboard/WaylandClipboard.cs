using RemoteDevices.Agent.Core.Clipboard;
using RemoteDevices.Agent.Linux.Portal;
using RemoteDevices.Link.Messages.Clipboard;

namespace RemoteDevices.Agent.Linux.Clipboard;

/// <summary>El portapapeles de un escritorio Wayland, con el mismo permiso que la imagen. Antes de tenerlo no hace nada.</summary>
internal sealed class WaylandClipboard : IClipboardDevice
{
    // El doble de lo que cabe en un mensaje, para que al arreglar los saltos de línea uno demasiado largo no parezca corto.
    private const int MostBytes = (2 * ClipboardText.MaximumBytes) + 4;

    private readonly WaylandDesktop _desktop;
    private readonly Lock _gate = new();
    private IDisposable? _use;
    private PortalSession? _session;
    private string? _pending;
    private int _copies;

    public WaylandClipboard(WaylandDesktop desktop)
    {
        _desktop = desktop;
        desktop.Opened += Attach;
    }

    public event Action<string>? Copied;

    public event Action? StateChanged;

    /// <summary>Mientras no se sepa si deja, se supone que sí.</summary>
    public ClipboardState State { get; private set; } = ClipboardState.Ready;

    public void Watch(bool isOn)
    {
        IDisposable? before;
        lock (_gate)
        {
            (before, _use) = (_use, isOn ? _desktop.Use() : null);
            _pending = null;
        }

        before?.Dispose(); // después de pedir el nuevo, para no cerrar el permiso entre los dos
        if (isOn && _desktop.Session is { } session)
        {
            Attach(session);
        }
    }

    public void Write(string text)
    {
        PortalClipboard? clipboard;
        lock (_gate)
        {
            clipboard = _desktop.Session?.Clipboard;
            _pending = clipboard is null ? text : null;
        }

        _ = clipboard?.OfferAsync(text);
    }

    private void Attach(PortalSession session)
    {
        string? pending;
        lock (_gate)
        {
            if (_session != session)
            {
                _session = session;
                if (session.Clipboard is { } added)
                {
                    added.TextCopied += () => _ = TakeAsync(added);
                }
            }

            (pending, _pending) = (_pending, null);
        }

        ClipboardState state = session.Clipboard is null ? ClipboardState.Unavailable : ClipboardState.Ready;
        if (state != State)
        {
            State = state;
            StateChanged?.Invoke();
        }

        if (pending is not null)
        {
            _ = session.Clipboard?.OfferAsync(pending);
        }
    }

    private async Task TakeAsync(PortalClipboard clipboard)
    {
        lock (_gate)
        {
            if (_use is null)
            {
                return;
            }
        }

        int copy = Interlocked.Increment(ref _copies);
        string? text = await clipboard.ReadAsync(MostBytes).ConfigureAwait(false);

        // Si mientras tanto se copió otra cosa, vale esa.
        if (text is not null && copy == Volatile.Read(ref _copies))
        {
            Copied?.Invoke(text);
        }
    }
}
