using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using RemoteDevices.Agent.Linux.Portal;
using Tmds.DBus.Protocol;

#pragma warning disable CA1416 // solo corre con un dbus-daemon abierto

namespace RemoteDevices.Agent.Tests.Wayland;

/// <summary>
/// Un escritorio inventado que contesta como el portal, en un bus de verdad para él solo. No da imágenes. Sin dbus-daemon
/// instalado, estas pruebas se omiten.
/// </summary>
public sealed class FakePortal : IAsyncDisposable, IPathMethodHandler
{
    private const string Properties = "org.freedesktop.DBus.Properties";
    private const uint KeyboardAndPointer = 3;

    private readonly Process? _bus;
    private DBusConnection? _connection;
    private string _session = "";
    private Task<string>? _pasting;

    private FakePortal()
    {
        try
        {
            _bus = Process.Start(new ProcessStartInfo("dbus-daemon", ["--session", "--nofork", "--print-address"])
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            });
            _bus!.ErrorDataReceived += (_, _) => { };
            _bus.BeginErrorReadLine();
            Address = _bus.StandardOutput.ReadLine();
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // No está.
        }
    }

    /// <summary>El bus, o null si no hay.</summary>
    public string? Address { get; }

    /// <summary>Qué contesta la persona: 0 que sí, 1 que no. Null si todavía lo piensa.</summary>
    public uint? Answer { get; set; } = 0;

    /// <summary>Si además deja manejar.</summary>
    public bool AllowsControl { get; set; } = true;

    /// <summary>Lo que este escritorio sabe manejar. Con 0 es como Sway, que solo deja ver.</summary>
    public uint Devices { get; set; } = KeyboardAndPointer;

    /// <summary>Si sabe de copiar y pegar, y si la persona deja.</summary>
    public (bool Exists, bool Allowed) Clipboard { get; set; } = (true, true);

    /// <summary>Si avisa de lo copiado cada vez que se lo piden, justo antes de contestar.</summary>
    public bool IsChatty { get; set; }

    /// <summary>Lo que hay copiado en el escritorio inventado.</summary>
    public string Copied { get; set; } = "";

    /// <summary>Lo que el agente entregó cuando alguien pegó, y si dijo que salió bien.</summary>
    public (string Text, bool IsDone)? Pasted { get; private set; }

    /// <summary>Todo lo que se pidió, en orden y con sus datos.</summary>
    public ConcurrentQueue<string> Calls { get; } = new();

    string IPathMethodHandler.Path => "/org/freedesktop/portal/desktop";

    bool IPathMethodHandler.HandlesChildPaths => true;

    public static async Task<FakePortal> StartAsync()
    {
        var portal = new FakePortal();
        Assert.SkipWhen(portal.Address is null, "Falta dbus-daemon.");

        await portal.ConnectAsync();

        // La respuesta llega en el hilo que lee el bus. Si la prueba siguiera ahí, el portal no podría contestar más.
        await Task.Yield();
        return portal;
    }

    /// <summary>La persona pulsa el botón de parar de su escritorio.</summary>
    public void Stop()
    {
        using MessageWriter writer = _connection!.GetMessageWriter();
        writer.WriteSignalHeader(null, _session, "org.freedesktop.portal.Session", "Closed");
        Assert.True(_connection.TrySendMessage(writer.CreateMessage()));
    }

    /// <summary>Alguien copia algo en este escritorio.</summary>
    /// <param name="wrapped">Como GNOME, que mete la lista de tipos dentro de otra cosa.</param>
    public void Copy(string text, string type = "text/plain;charset=utf-8", bool isOurs = false, bool wrapped = true)
    {
        Copied = text;
        VariantValue types = VariantValue.Array(new[] { "otro/tipo", type });
        using MessageWriter writer = _connection!.GetMessageWriter();
        writer.WriteSignalHeader(null, "/org/freedesktop/portal/desktop", PortalClipboard.Interface, "SelectionOwnerChanged", "oa{sv}");
        writer.WriteObjectPath(_session);
        writer.WriteDictionary(new Dictionary<string, VariantValue>
        {
            ["mime_types"] = wrapped ? VariantValue.Struct(types) : types,
            ["session_is_owner"] = isOurs,
        });
        Assert.True(_connection.TrySendMessage(writer.CreateMessage()));
    }

    /// <summary>Alguien pega: el portal le pide el texto al agente.</summary>
    public void Paste()
    {
        Pasted = null;
        using MessageWriter writer = _connection!.GetMessageWriter();
        writer.WriteSignalHeader(null, "/org/freedesktop/portal/desktop", PortalClipboard.Interface, "SelectionTransfer", "osu");
        writer.WriteObjectPath(_session);
        writer.WriteString("text/plain;charset=utf-8");
        writer.WriteUInt32(5);
        Assert.True(_connection.TrySendMessage(writer.CreateMessage()));
    }

    ValueTask IPathMethodHandler.HandleMethodAsync(MethodContext context)
    {
        Message request = context.Request;
        string member = request.MemberAsString!;
        Reader reader = request.GetBodyReader();
        if (request.InterfaceAsString == Properties)
        {
            ReplyProperty(context, reader.ReadString(), reader.ReadString());
            return default;
        }

        switch (member)
        {
            case "CreateSession":
                Dictionary<string, VariantValue> about = reader.ReadDictionaryOfStringToVariantValue();
                _session = $"/org/freedesktop/portal/desktop/session/test/{about["session_handle_token"].GetString()}";
                Calls.Enqueue(member);
                Respond(context, about, 0, static (ref MessageWriter writer, string session) => WriteText(ref writer, "session_handle", session));
                break;
            case "SelectDevices" or "SelectSources":
                reader.ReadObjectPath();
                Dictionary<string, VariantValue> options = reader.ReadDictionaryOfStringToVariantValue();
                Calls.Enqueue(options.TryGetValue("restore_token", out VariantValue token) ? $"{member} {token.GetString()}" : member);
                Respond(context, options, 0, static (ref MessageWriter _, string _) => { });
                break;
            case "Start":
                reader.ReadObjectPath();
                reader.ReadString();
                Calls.Enqueue(member);
                Respond(context, reader.ReadDictionaryOfStringToVariantValue(), Answer, AllowsControl ? WriteControl : WriteScreens);
                break;
            case "SelectionRead":
                Calls.Enqueue(member);
                if (IsChatty)
                {
                    Copy("año €", isOurs: true);
                }

                var copied = new AnonymousPipeServerStream(PipeDirection.Out);
                ReplyPipe(context, copied);
                _ = Task.Run(() =>
                {
                    using (copied)
                    {
                        copied.Write(Encoding.UTF8.GetBytes(Copied));
                    }
                });
                break;
            case "SelectionWrite":
                Calls.Enqueue(member);
                var pasted = new AnonymousPipeServerStream(PipeDirection.In);
                ReplyPipe(context, pasted);
                _pasting = Task.Run(() =>
                {
                    using var text = new StreamReader(pasted, Encoding.UTF8);
                    return text.ReadToEnd();
                });
                break;
            case "SelectionWriteDone":
                reader.ReadObjectPath();
                reader.ReadUInt32();
                bool isDone = reader.ReadBool();
                Calls.Enqueue(member);
                _ = Task.Run(async () => Pasted = (_pasting is null ? "" : await _pasting, isDone));
                using (MessageWriter writer = context.CreateReplyWriter(null!))
                {
                    context.Reply(writer.CreateMessage());
                }

                break;
            case "Close":
                Calls.Enqueue(request.PathAsString!.Contains("/request/", StringComparison.Ordinal) ? "Close request" : "Close session");
                break;
            default:
                reader.ReadObjectPath();
                reader.ReadDictionaryOfStringToVariantValue();
                string data = request.SignatureAsString switch
                {
                    "oa{sv}iu" => $" {reader.ReadInt32():X} {reader.ReadUInt32()}",
                    "oa{sv}udd" => string.Create(System.Globalization.CultureInfo.InvariantCulture, $" {reader.ReadUInt32()} {reader.ReadDouble():F1} {reader.ReadDouble():F1}"),
                    "oa{sv}ui" => $" {reader.ReadUInt32()} {reader.ReadInt32()}",
                    _ => "",
                };
                Calls.Enqueue(member + data);
                using (MessageWriter writer = context.CreateReplyWriter(null!))
                {
                    context.Reply(writer.CreateMessage());
                }

                break;
        }

        return default;
    }

    public async ValueTask DisposeAsync()
    {
        _connection?.Dispose();
        if (_bus is not null)
        {
            _bus.Kill();
            await _bus.WaitForExitAsync();
            _bus.Dispose();
        }
    }

    private delegate void WriteResults(ref MessageWriter writer, string session);

    private static void WriteText(ref MessageWriter writer, string name, string value)
    {
        writer.WriteDictionaryEntryStart();
        writer.WriteString(name);
        writer.WriteVariant(value);
    }

    private static void ReplyPipe(MethodContext context, AnonymousPipeServerStream pipe)
    {
        using MessageWriter writer = context.CreateReplyWriter("h");
        writer.WriteHandle(pipe.ClientSafePipeHandle);
        context.Reply(writer.CreateMessage());
    }

    private void WriteControl(ref MessageWriter writer, string session)
    {
        WriteScreens(ref writer, session);
        writer.WriteDictionaryEntryStart();
        writer.WriteString("devices");
        writer.WriteVariant(KeyboardAndPointer);
        writer.WriteDictionaryEntryStart();
        writer.WriteString("clipboard_enabled");
        writer.WriteVariant(Clipboard.Allowed);
    }

    /// <summary>Dos pantallas, y la de la derecha antes.</summary>
    private static void WriteScreens(ref MessageWriter writer, string session)
    {
        WriteText(ref writer, "restore_token", "secreto");
        writer.WriteDictionaryEntryStart();
        writer.WriteString("streams");
        writer.WriteSignature("a(ua{sv})"u8);
        ArrayStart screens = writer.WriteArrayStart(DBusType.Struct);
        foreach ((uint node, int left, int width, int height) in new[] { (8u, 1000, 500, 400), (7u, 0, 1000, 800) })
        {
            writer.WriteStructureStart();
            writer.WriteUInt32(node);
            writer.WriteDictionary(new Dictionary<string, VariantValue>
            {
                ["position"] = VariantValue.Struct(left, 0),
                ["size"] = VariantValue.Struct(width, height),
            });
        }

        writer.WriteArrayEnd(screens);
    }

    private async Task ConnectAsync()
    {
        _connection = new DBusConnection(Address!);
        await _connection.ConnectAsync();
        _connection.AddMethodHandler(this);
        await _connection.RequestNameAsync("org.freedesktop.portal.Desktop", RequestNameOptions.None);
    }

    private void ReplyProperty(MethodContext context, string part, string name)
    {
        uint value = name switch
        {
            "AvailableDeviceTypes" => Devices,
            "AvailableCursorModes" => 7,
            _ when part == PortalClipboard.Interface => Clipboard.Exists ? 1u : 0,
            _ => part == PortalClient.RemoteDesktop ? 2u : 5u,
        };
        using MessageWriter writer = context.CreateReplyWriter("v");
        writer.WriteVariant(value);
        context.Reply(writer.CreateMessage());
    }

    /// <summary>Contesta con el nombre del pedido, y con el resultado después.</summary>
    private void Respond(MethodContext context, Dictionary<string, VariantValue> options, uint? code, WriteResults results)
    {
        string sender = context.Request.SenderAsString!.TrimStart(':').Replace('.', '_');
        string request = $"/org/freedesktop/portal/desktop/request/{sender}/{options["handle_token"].GetString()}";
        using (MessageWriter reply = context.CreateReplyWriter("o"))
        {
            reply.WriteObjectPath(request);
            context.Reply(reply.CreateMessage());
        }

        if (code is not { } answer)
        {
            return;
        }

        MessageWriter signal = _connection!.GetMessageWriter();
        signal.WriteSignalHeader(null, request, "org.freedesktop.portal.Request", "Response", "ua{sv}");
        signal.WriteUInt32(answer);
        ArrayStart start = signal.WriteDictionaryStart();
        if (answer == 0)
        {
            results(ref signal, _session);
        }

        signal.WriteDictionaryEnd(start);
        _connection.TrySendMessage(signal.CreateMessage());
        signal.Dispose();
    }
}
