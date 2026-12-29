using System.Collections.Concurrent;
using System.Threading.Channels;
using Microsoft.Win32.SafeHandles;
using Tmds.DBus.Protocol;

namespace RemoteDevices.Agent.Linux.Portal;

/// <summary>Una pantalla que la persona dejó ver.</summary>
/// <param name="Node">Qué es dentro de PipeWire. También sirve para decir en qué pantalla está el ratón.</param>
/// <param name="Left">Su lugar en el escritorio.</param>
/// <param name="Top">Igual, hacia abajo.</param>
/// <param name="Width">Ancho para el ratón, que con la pantalla ampliada no son píxeles. Cero si no lo dijo.</param>
/// <param name="Height">Alto, igual.</param>
internal sealed record PortalScreen(uint Node, int Left, int Top, int Width, int Height);

/// <summary>Lo que se sabe de una pantalla al recibir su imagen.</summary>
/// <param name="Width">Ancho, en píxeles.</param>
/// <param name="Height">Alto.</param>
/// <param name="Pointer">Dónde está el ratón, o null si está en otra.</param>
internal readonly record struct ScreenSight(int Width, int Height, (int X, int Y)? Pointer);

/// <summary>El permiso de la persona para ver y manejar este escritorio, mientras dure.</summary>
internal sealed class PortalSession : IAsyncDisposable
{
    private const uint Keyboard = 1;
    private const uint Pointer = 2;
    private const uint Monitors = 1;
    private const uint CursorInPicture = 2;
    private const uint CursorApart = 4;
    private const uint UntilRevoked = 2;

    private readonly PortalClient _client;
    private readonly string _session;
    private readonly CancellationTokenSource _closed = new();
    // El portal atiende cada aviso en un hilo distinto. Sin esperar a que reciba uno antes de mandar el siguiente, una tecla
    // puede subir antes de haber bajado.
    private readonly Channel<Func<Task>> _notices = Channel.CreateUnbounded<Func<Task>>(new UnboundedChannelOptions { SingleReader = true });
    private readonly Task _sending;
    private readonly ConcurrentDictionary<uint, ScreenSight> _sights = new();
    private IDisposable? _watch;

    private PortalSession(PortalClient client, string session)
    {
        (_client, _session) = (client, session);
        _sending = Task.Run(SendAsync);
    }

    /// <summary>Ordenadas de izquierda a derecha.</summary>
    public IReadOnlyList<PortalScreen> Screens { get; private set; } = [];

    public bool CanControl { get; private set; }

    /// <summary>Este escritorio sabe dejar manejar, aunque la persona no lo haya elegido.</summary>
    public bool CouldControl { get; private set; }

    /// <summary>El puntero viene aparte y no dibujado en la imagen.</summary>
    public bool HasCursorApart { get; private set; }

    /// <summary>Con esto el escritorio no vuelve a preguntar, si la persona marcó que lo recuerde. Sirve una sola vez.</summary>
    public string? RestoreToken { get; private set; }

    /// <summary>Lo que se copia y se pega, o null si este escritorio no deja.</summary>
    public PortalClipboard? Clipboard { get; private set; }

    /// <summary>El escritorio cerró la sesión.</summary>
    public CancellationToken Closed => _closed.Token;

    /// <summary>Sus pantallas ya no sirven, y para seguir hay que abrir otra sesión.</summary>
    public bool IsStale { get; set; }

    /// <param name="address">Bus de la sesión, o null para el de siempre.</param>
    /// <param name="restoreToken">El de la vez anterior, si hay.</param>
    /// <param name="cancellation">Quita la pregunta.</param>
    /// <exception cref="PortalException">La persona dijo que no, o este escritorio no puede.</exception>
    public static async Task<PortalSession> OpenAsync(string? address, string? restoreToken, CancellationToken cancellation)
    {
        PortalClient client = await PortalClient.ConnectAsync(address).ConfigureAwait(false);
        PortalSession? session = null;
        try
        {
            // Los escritorios hechos con wlroots, como Sway, dejan ver pero no manejar.
            uint devices = await client.PropertyAsync(PortalClient.RemoteDesktop, "AvailableDeviceTypes").ConfigureAwait(false);
            string @interface = (devices & (Keyboard | Pointer)) != 0 ? PortalClient.RemoteDesktop : PortalClient.ScreenCast;
            uint version = await client.PropertyAsync(@interface, "version").ConfigureAwait(false);
            if (version == 0)
            {
                throw new PortalException(false, "Este escritorio no tiene un portal para compartir la pantalla.");
            }

            session = new PortalSession(client, await client.CreateSessionAsync(@interface, cancellation).ConfigureAwait(false));
            session._watch = await client.WatchClosedAsync(session._session, session._closed.Cancel).ConfigureAwait(false);
            await session.StartAsync(@interface, devices & (Keyboard | Pointer), version, restoreToken, cancellation).ConfigureAwait(false);
            return session;
        }
        catch (Exception error)
        {
            if (session is null)
            {
                client.Dispose();
            }
            else
            {
                await session.DisposeAsync().ConfigureAwait(false);
            }

            throw error is DBusExceptionBase ? new PortalException(false, "Falló el portal.", error) : error;
        }
    }

    public Task<SafeFileHandle> OpenPipeWireAsync() => _client.OpenPipeWireAsync(_session);

    /// <summary>Apunta lo último que se vio de una pantalla.</summary>
    public void Saw(uint node, ScreenSight sight) => _sights[node] = sight;

    /// <summary>Lo último que se vio de una pantalla, o null si todavía no se mira.</summary>
    public ScreenSight? SightOf(uint node) => _sights.TryGetValue(node, out ScreenSight sight) ? sight : null;

    public void Move(uint node, double x, double y) => Send(
        "NotifyPointerMotionAbsolute", "udd", (ref MessageWriter writer) =>
        {
            writer.WriteUInt32(node);
            writer.WriteDouble(x);
            writer.WriteDouble(y);
        });

    /// <summary>Avanza desde donde esté el ratón.</summary>
    public void MoveBy(double right, double down) => Send(
        "NotifyPointerMotion", "dd", (ref MessageWriter writer) =>
        {
            writer.WriteDouble(right);
            writer.WriteDouble(down);
        });

    /// <param name="button">Número de Linux.</param>
    /// <param name="isDown">Baja o sube.</param>
    public void Button(int button, bool isDown) => Pair("NotifyPointerButton", button, isDown);

    /// <param name="isSideways">De lado, o arriba y abajo.</param>
    /// <param name="steps">Hacia la derecha o hacia abajo.</param>
    public void Wheel(bool isSideways, int steps) => Send(
        "NotifyPointerAxisDiscrete", "ui", (ref MessageWriter writer) =>
        {
            writer.WriteUInt32(isSideways ? 1u : 0u);
            writer.WriteInt32(steps);
        });

    /// <param name="keysym">La tecla o el signo, con el número de X11.</param>
    /// <param name="isDown">Baja o sube.</param>
    public void Key(uint keysym, bool isDown) => Pair("NotifyKeyboardKeysym", (int)keysym, isDown);

    /// <param name="code">La tecla, con el número de Linux.</param>
    /// <param name="isDown">Baja o sube.</param>
    public void Code(int code, bool isDown) => Pair("NotifyKeyboardKeycode", code, isDown);

    public async ValueTask DisposeAsync()
    {
        // Lo último suele ser soltar teclas.
        _notices.Writer.TryComplete();
        await Task.WhenAny(_sending, Task.Delay(TimeSpan.FromSeconds(1))).ConfigureAwait(false);
        _watch?.Dispose();
        Clipboard?.Dispose();
        _client.CloseSession(_session);
        _client.Dispose();
        _closed.Dispose();
    }

    private void Send(string member, string signature, PortalClient.WriteArguments arguments) =>
        _notices.Writer.TryWrite(() => _client.NotifyAsync(member, _session, signature, arguments));

    private async Task SendAsync()
    {
        await foreach (Func<Task> notice in _notices.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            try
            {
                await notice().ConfigureAwait(false);
            }
            catch (DBusErrorReplyException)
            {
                // Un signo que no quiso no impide los demás.
            }
            catch (DBusExceptionBase)
            {
                return;
            }
        }
    }

    private void Pair(string member, int which, bool isDown) => Send(
        member, "iu", (ref MessageWriter writer) =>
        {
            writer.WriteInt32(which);
            writer.WriteUInt32(isDown ? 1u : 0u);
        });

    private async Task StartAsync(string @interface, uint devices, uint version, string? restoreToken, CancellationToken cancellation)
    {
        uint cursors = await _client.PropertyAsync(PortalClient.ScreenCast, "AvailableCursorModes").ConfigureAwait(false);
        HasCursorApart = (cursors & CursorApart) != 0;
        var sources = new Dictionary<string, VariantValue> { ["types"] = Monitors, ["multiple"] = true };
        if (HasCursorApart || (cursors & CursorInPicture) != 0)
        {
            sources["cursor_mode"] = HasCursorApart ? CursorApart : CursorInPicture;
        }

        // Recordar el permiso se pide en un sitio o en el otro, y cada uno lo aprendió en una versión distinta.
        bool control = CouldControl = @interface == PortalClient.RemoteDesktop;
        var remembering = new Dictionary<string, VariantValue>();
        if (version >= (control ? 2 : 4))
        {
            remembering["persist_mode"] = UntilRevoked;
            if (restoreToken is not null)
            {
                remembering["restore_token"] = restoreToken;
            }
        }

        if (control)
        {
            remembering["types"] = devices;
            await _client.RequestAsync(@interface, "SelectDevices", _session, remembering, cancellation).ConfigureAwait(false);
        }
        else
        {
            foreach ((string name, VariantValue value) in remembering)
            {
                sources[name] = value;
            }
        }

        await _client.RequestAsync(PortalClient.ScreenCast, "SelectSources", _session, sources, cancellation).ConfigureAwait(false);
        PortalClipboard? clipboard = Clipboard = control ? await PortalClipboard.RequestAsync(_client, _session).ConfigureAwait(false) : null;
        Dictionary<string, VariantValue> started = await _client.StartAsync(@interface, _session, cancellation).ConfigureAwait(false);
        Screens = started.TryGetValue("streams", out VariantValue streams) ? ReadScreens(streams) : [];
        CanControl = started.TryGetValue("devices", out VariantValue granted) && (granted.GetUInt32() & (Keyboard | Pointer)) == (Keyboard | Pointer);
        if (clipboard is not null && !(started.TryGetValue("clipboard_enabled", out VariantValue enabled) && enabled.GetBool()))
        {
            clipboard.Dispose();
            Clipboard = null;
        }

        RestoreToken = started.TryGetValue("restore_token", out VariantValue token) ? token.GetString() : null;
        if (Screens.Count == 0)
        {
            throw new PortalException(true, "No se dejó ver ninguna pantalla.");
        }
    }

    private static PortalScreen[] ReadScreens(VariantValue streams)
    {
        var screens = new List<PortalScreen>();
        for (int index = 0; index < streams.Count; index++)
        {
            VariantValue stream = streams.GetItem(index);
            Dictionary<string, VariantValue> about = stream.GetItem(1).GetDictionary<string, VariantValue>();
            (int left, int top) = ReadPair(about, "position");
            (int width, int height) = ReadPair(about, "size");
            screens.Add(new PortalScreen(stream.GetItem(0).GetUInt32(), left, top, width, height));
        }

        return [.. screens.OrderBy(screen => screen.Left).ThenBy(screen => screen.Top)];
    }

    private static (int First, int Second) ReadPair(Dictionary<string, VariantValue> about, string name) =>
        about.TryGetValue(name, out VariantValue pair) && pair.Count == 2 ? (pair.GetItem(0).GetInt32(), pair.GetItem(1).GetInt32()) : (0, 0);
}
