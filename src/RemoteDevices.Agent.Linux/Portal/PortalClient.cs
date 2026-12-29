using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Tmds.DBus.Protocol;

namespace RemoteDevices.Agent.Linux.Portal;

/// <summary>El escritorio no quiso, o no sabe hacer lo que se le pidió.</summary>
/// <param name="isDenied">Lo decidió la persona.</param>
/// <param name="message">Para el registro.</param>
/// <param name="inner">Origen.</param>
internal sealed class PortalException(bool isDenied, string message, Exception? inner = null) : Exception(message, inner)
{
    public bool IsDenied { get; } = isDenied;
}

/// <summary>
/// Habla con el portal del escritorio, que es quien pregunta a la persona. Un pedido no contesta enseguida: da un objeto, y la
/// respuesta llega después como un aviso de ese objeto.
/// </summary>
internal sealed class PortalClient : IDisposable
{
    public const string RemoteDesktop = "org.freedesktop.portal.RemoteDesktop";
    public const string ScreenCast = "org.freedesktop.portal.ScreenCast";
    private const string Service = "org.freedesktop.portal.Desktop";
    private const string Desktop = "/org/freedesktop/portal/desktop";
    private const uint Accepted = 0;
    private const uint Cancelled = 1;

    private readonly DBusConnection _connection;
    private int _tokens;

    private PortalClient(DBusConnection connection) => _connection = connection;

    /// <param name="address">Dónde está el bus de la sesión, o null para el de siempre.</param>
    /// <exception cref="PortalException">No hay bus.</exception>
    public static async Task<PortalClient> ConnectAsync(string? address)
    {
        address ??= DBusAddress.Session ?? throw new PortalException(false, "No hay un bus de sesión.");
        var connection = new DBusConnection(address);
        try
        {
            await connection.ConnectAsync().ConfigureAwait(false);
            return new PortalClient(connection);
        }
        catch (DBusExceptionBase error)
        {
            connection.Dispose();
            throw new PortalException(false, "No se pudo usar el bus de la sesión.", error);
        }
    }

    /// <summary>Un número que publica el portal, o 0 si no tiene esa parte.</summary>
    public async Task<uint> PropertyAsync(string @interface, string name)
    {
        MessageBuffer message;
        using (MessageWriter writer = _connection.GetMessageWriter())
        {
            writer.WriteMethodCallHeader(Service, Desktop, "org.freedesktop.DBus.Properties", "Get", "ss");
            writer.WriteString(@interface);
            writer.WriteString(name);
            message = writer.CreateMessage();
        }

        try
        {
            return await _connection.CallMethodAsync(message, static (Message reply, object? _) =>
            {
                Reader reader = reply.GetBodyReader();
                return reader.ReadVariantValue().GetUInt32();
            }).ConfigureAwait(false);
        }
        catch (DBusErrorReplyException)
        {
            return 0;
        }
    }

    /// <summary>Crea la sesión y da su nombre.</summary>
    public async Task<string> CreateSessionAsync(string @interface, CancellationToken cancellation)
    {
        Dictionary<string, VariantValue> reply = await RequestAsync(
            @interface,
            "CreateSession",
            "a{sv}",
            static (ref MessageWriter _) => { },
            new() { ["session_handle_token"] = NextToken() },
            cancellation).ConfigureAwait(false);
        return reply["session_handle"].GetString();
    }

    /// <summary>Un pedido sobre una sesión que ya existe.</summary>
    public Task<Dictionary<string, VariantValue>> RequestAsync(
        string @interface, string member, string session, Dictionary<string, VariantValue> options, CancellationToken cancellation) =>
        RequestAsync(@interface, member, "oa{sv}", (ref MessageWriter writer) => writer.WriteObjectPath(session), options, cancellation);

    /// <summary>Pregunta a la persona y espera lo que haga falta.</summary>
    public Task<Dictionary<string, VariantValue>> StartAsync(string @interface, string session, CancellationToken cancellation) =>
        RequestAsync(
            @interface,
            "Start",
            "osa{sv}",
            (ref MessageWriter writer) =>
            {
                writer.WriteObjectPath(session);
                writer.WriteString(""); // el aviso no va pegado a ninguna ventana
            },
            [],
            cancellation);

    /// <summary>Por dónde llegan las imágenes.</summary>
    public Task<SafeFileHandle> OpenPipeWireAsync(string session) =>
        CallForPipeAsync(ScreenCast, "OpenPipeWireRemote", session, "a{sv}", static (ref MessageWriter writer) =>
            writer.WriteDictionary(new Dictionary<string, VariantValue>()));

    /// <summary>Avisa cuando el escritorio cierra la sesión, por ejemplo porque la persona pulsó su botón de parar.</summary>
    public ValueTask<IDisposable> WatchClosedAsync(string session, Action closed) =>
        _connection.AddMatchAsync(
            new MatchRule { Type = MessageType.Signal, Sender = Service, Path = session, Interface = "org.freedesktop.portal.Session", Member = "Closed" },
            notification => closed(),
            emitOnCapturedContext: false,
            ObserverFlags.EmitOnConnectionClosed);

    /// <summary>Escucha un aviso del portal, sea de la sesión que sea.</summary>
    public ValueTask<IDisposable> WatchSignalAsync<T>(string @interface, string member, MessageValueReader<T> read, Action<T> received) =>
        _connection.AddMatchAsync(
            new MatchRule { Type = MessageType.Signal, Sender = Service, Path = Desktop, Interface = @interface, Member = member },
            read,
            (Notification<T> notification) =>
            {
                if (notification.HasValue)
                {
                    received(notification.Value);
                }
            },
            emitOnCapturedContext: false);

    /// <summary>Manda algo del ratón o del teclado, y termina cuando el portal lo recibió.</summary>
    public Task NotifyAsync(string member, string session, string signature, WriteArguments arguments) =>
        CallAsync(RemoteDesktop, member, session, "a{sv}" + signature, (ref MessageWriter writer) =>
        {
            writer.WriteDictionary(new Dictionary<string, VariantValue>());
            arguments(ref writer);
        });

    /// <summary>Un pedido sobre una sesión que se contesta enseguida.</summary>
    public Task CallAsync(string @interface, string member, string session, string signature, WriteArguments arguments) =>
        _connection.CallMethodAsync(Compose(@interface, member, session, signature, arguments));

    /// <summary>Uno que contesta con un sitio por donde leer o escribir.</summary>
    public async Task<SafeFileHandle> CallForPipeAsync(string @interface, string member, string session, string signature, WriteArguments arguments) =>
        await _connection.CallMethodAsync(Compose(@interface, member, session, signature, arguments), static (Message reply, object? _) =>
        {
            Reader reader = reply.GetBodyReader();
            return reader.ReadHandle<SafeFileHandle>();
        }).ConfigureAwait(false) ?? throw new PortalException(false, $"El portal no contestó bien a {member}.");

    public void CloseSession(string session)
    {
        using MessageWriter writer = _connection.GetMessageWriter();
        writer.WriteMethodCallHeader(Service, session, "org.freedesktop.portal.Session", "Close", null, MessageFlags.NoReplyExpected);
        _connection.TrySendMessage(writer.CreateMessage());
    }

    public void Dispose() => _connection.Dispose();

    /// <summary>Escribe los datos de un pedido.</summary>
    public delegate void WriteArguments(ref MessageWriter writer);

    private MessageBuffer Compose(string @interface, string member, string session, string signature, WriteArguments arguments)
    {
        MessageWriter writer = _connection.GetMessageWriter();
        try
        {
            writer.WriteMethodCallHeader(Service, Desktop, @interface, member, "o" + signature);
            writer.WriteObjectPath(session);
            arguments(ref writer);
            return writer.CreateMessage();
        }
        finally
        {
            writer.Dispose();
        }
    }

    private string NextToken() => $"remotedevices{Environment.ProcessId}_{Interlocked.Increment(ref _tokens)}";

    private async Task<Dictionary<string, VariantValue>> RequestAsync(
        string @interface,
        string member,
        string signature,
        WriteArguments arguments,
        Dictionary<string, VariantValue> options,
        CancellationToken cancellation)
    {
        // Se escucha la respuesta antes de pedir, porque puede llegar antes que el nombre del objeto.
        string token = NextToken();
        string sender = _connection.UniqueName!.TrimStart(':').Replace('.', '_');
        string request = $"{Desktop}/request/{sender}/{token}";
        var answer = new TaskCompletionSource<(uint Code, Dictionary<string, VariantValue> Results)>(TaskCreationOptions.RunContinuationsAsynchronously);
        using IDisposable watch = await _connection.AddMatchAsync(
            new MatchRule { Type = MessageType.Signal, Sender = Service, Path = request, Interface = "org.freedesktop.portal.Request", Member = "Response" },
            static (Message signal, object? _) =>
            {
                Reader reader = signal.GetBodyReader();
                return (reader.ReadUInt32(), reader.ReadDictionaryOfStringToVariantValue());
            },
            (Notification<(uint, Dictionary<string, VariantValue>)> notification) =>
            {
                if (notification.HasValue)
                {
                    answer.TrySetResult(notification.Value);
                }
                else
                {
                    answer.TrySetException(new PortalException(false, "Se cortó el bus de la sesión.", notification.CompletionReason));
                }
            },
            emitOnCapturedContext: false,
            ObserverFlags.EmitOnConnectionClosed).ConfigureAwait(false);

        options["handle_token"] = token;
        try
        {
            await _connection.CallMethodAsync(Write()).ConfigureAwait(false);
        }
        catch (DBusErrorReplyException error)
        {
            throw new PortalException(false, $"El portal no aceptó {member}: {error.ErrorName}", error);
        }

        try
        {
            (uint code, Dictionary<string, VariantValue> results) = await answer.Task.WaitAsync(cancellation).ConfigureAwait(false);
            return code == Accepted ? results : throw new PortalException(code == Cancelled, $"El portal contestó {code} a {member}.");
        }
        catch (OperationCanceledException)
        {
            // Quita la pregunta de la pantalla.
            using MessageWriter writer = _connection.GetMessageWriter();
            writer.WriteMethodCallHeader(Service, request, "org.freedesktop.portal.Request", "Close", null, MessageFlags.NoReplyExpected);
            _connection.TrySendMessage(writer.CreateMessage());
            throw;
        }

        MessageBuffer Write()
        {
            MessageWriter writer = _connection.GetMessageWriter();
            try
            {
                writer.WriteMethodCallHeader(Service, Desktop, @interface, member, signature);
                arguments(ref writer);
                writer.WriteDictionary(options);
                return writer.CreateMessage();
            }
            finally
            {
                writer.Dispose();
            }
        }
    }
}
