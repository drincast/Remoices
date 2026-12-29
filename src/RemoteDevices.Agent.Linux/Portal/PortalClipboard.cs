using System.Diagnostics;
using System.Text;
using Microsoft.Win32.SafeHandles;
using RemoteDevices.Agent.Linux.Native;
using Tmds.DBus.Protocol;

namespace RemoteDevices.Agent.Linux.Portal;

/// <summary>El portapapeles del escritorio, dentro de una sesión del portal. Solo pide el texto cuando alguien lo va a leer.</summary>
internal sealed class PortalClipboard : IDisposable
{
    public const string Interface = "org.freedesktop.portal.Clipboard";
    private const string Utf8Text = "text/plain;charset=utf-8";
    private const int BlockSize = 4096; // en una tubería con sitio, esto se escribe siempre de una vez

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    private readonly PortalClient _client;
    private readonly string _session;
    private List<IDisposable> _watches = [];
    private volatile string? _offered;

    private PortalClipboard(PortalClient client, string session) => (_client, _session) = (client, session);

    /// <summary>Otro programa copió un texto.</summary>
    public event Action? TextCopied;

    /// <summary>Pide usarlo. Tiene que ser antes de empezar la sesión, que es cuando el escritorio pregunta.</summary>
    /// <returns>Null si este escritorio no sabe.</returns>
    public static async Task<PortalClipboard?> RequestAsync(PortalClient client, string session)
    {
        if (await client.PropertyAsync(Interface, "version").ConfigureAwait(false) == 0)
        {
            return null;
        }

        var clipboard = new PortalClipboard(client, session);
        try
        {
            clipboard._watches =
            [
                await client.WatchSignalAsync(Interface, "SelectionOwnerChanged", ReadOwner, clipboard.OnOwner).ConfigureAwait(false),
                await client.WatchSignalAsync(Interface, "SelectionTransfer", ReadTransfer, clipboard.OnTransfer).ConfigureAwait(false),
            ];
            await client.CallAsync(Interface, "RequestClipboard", session, "a{sv}", WriteNothing).ConfigureAwait(false);
            return clipboard;
        }
        catch (DBusErrorReplyException)
        {
            clipboard.Dispose();
            return null;
        }
    }

    /// <summary>Pone un texto. El escritorio lo pide después, cada vez que alguien lo pega.</summary>
    public async Task OfferAsync(string text)
    {
        _offered = text;
        try
        {
            await _client.CallAsync(Interface, "SetSelection", _session, "a{sv}", static (ref MessageWriter writer) =>
                writer.WriteDictionary(new Dictionary<string, VariantValue>
                {
                    ["mime_types"] = VariantValue.Array(new[] { Utf8Text, "text/plain", "UTF8_STRING", "STRING", "TEXT" }),
                })).ConfigureAwait(false);
        }
        catch (DBusExceptionBase)
        {
            // La sesión se cerró justo ahora: quien mira el permiso ya lo sabe.
        }
    }

    /// <summary>Lee lo copiado. Null si ya no está o el programa que lo tiene no contesta.</summary>
    /// <param name="mostBytes">Lo que sobra no se lee.</param>
    public async Task<string?> ReadAsync(int mostBytes)
    {
        try
        {
            using SafeFileHandle pipe = await _client.CallForPipeAsync(
                Interface, "SelectionRead", _session, "s", static (ref MessageWriter writer) => writer.WriteString(Utf8Text)).ConfigureAwait(false);
            await Task.Yield(); // la respuesta llega en el hilo del bus, que no puede quedarse esperando
            return ReadAll(pipe, mostBytes);
        }
        catch (Exception error) when (error is DBusExceptionBase or PortalException)
        {
            return null;
        }
    }

    public void Dispose()
    {
        foreach (IDisposable watch in _watches)
        {
            watch.Dispose();
        }
    }

    private static void WriteNothing(ref MessageWriter writer) => writer.WriteDictionary(new Dictionary<string, VariantValue>());

    private static (string Session, Dictionary<string, VariantValue> About) ReadOwner(Message signal, object? state)
    {
        Reader reader = signal.GetBodyReader();
        return (reader.ReadObjectPathAsString(), reader.ReadDictionaryOfStringToVariantValue());
    }

    private static (string Session, string Type, uint Serial) ReadTransfer(Message signal, object? state)
    {
        Reader reader = signal.GetBodyReader();
        return (reader.ReadObjectPathAsString(), reader.ReadString(), reader.ReadUInt32());
    }

    private static bool HasText(Dictionary<string, VariantValue> about)
    {
        if (!about.TryGetValue("mime_types", out VariantValue types))
        {
            return false;
        }

        // GNOME mete la lista dentro de otra cosa.
        VariantValue list = types.Type == VariantValueType.Struct && types.Count == 1 ? types.GetItem(0) : types;
        return list.Type == VariantValueType.Array && list.ItemType == VariantValueType.String && list.GetArray<string>().Contains(Utf8Text);
    }

    private static unsafe string? ReadAll(SafeFileHandle pipe, int mostBytes)
    {
        using var all = new MemoryStream();
        byte[] block = new byte[64 * 1024];
        long started = Stopwatch.GetTimestamp();
        while (all.Length < mostBytes)
        {
            if (!LibC.WaitFor(pipe, LibC.PollIn, Patience - Stopwatch.GetElapsedTime(started)))
            {
                return null;
            }

            nint count;
            fixed (byte* data = block)
            {
                count = LibC.Read((int)pipe.DangerousGetHandle(), data, (nuint)block.Length);
            }

            if (count < 0)
            {
                return null;
            }

            if (count == 0)
            {
                break;
            }

            all.Write(block, 0, (int)count);
        }

        return Encoding.UTF8.GetString(all.GetBuffer().AsSpan(0, (int)Math.Min(all.Length, mostBytes)));
    }

    private static unsafe bool WriteAll(SafeFileHandle pipe, byte[] content)
    {
        long started = Stopwatch.GetTimestamp();
        for (int sent = 0; sent < content.Length;)
        {
            if (!LibC.WaitFor(pipe, LibC.PollOut, Patience - Stopwatch.GetElapsedTime(started)))
            {
                return false;
            }

            fixed (byte* data = content)
            {
                nint count = LibC.Write((int)pipe.DangerousGetHandle(), data + sent, (nuint)Math.Min(BlockSize, content.Length - sent));
                if (count <= 0)
                {
                    return false; // quien pegaba se cerró
                }

                sent += (int)count;
            }
        }

        return true;
    }

    private void OnOwner((string Session, Dictionary<string, VariantValue> About) change)
    {
        if (change.Session != _session)
        {
            return;
        }

        bool isOurs = change.About.TryGetValue("session_is_owner", out VariantValue own) && own.GetBool();
        if (!isOurs)
        {
            _offered = null;
            if (HasText(change.About))
            {
                TextCopied?.Invoke();
            }
        }
    }

    private void OnTransfer((string Session, string Type, uint Serial) asked)
    {
        if (asked.Session == _session)
        {
            _ = Task.Run(() => GiveAsync(asked.Serial, _offered));
        }
    }

    private async Task GiveAsync(uint serial, string? text)
    {
        try
        {
            bool given = false;
            if (text is not null)
            {
                using SafeFileHandle pipe = await _client.CallForPipeAsync(
                    Interface, "SelectionWrite", _session, "u", (ref MessageWriter writer) => writer.WriteUInt32(serial)).ConfigureAwait(false);
                await Task.Yield();
                given = WriteAll(pipe, Encoding.UTF8.GetBytes(text));
            }

            await _client.CallAsync(Interface, "SelectionWriteDone", _session, "ub", (ref MessageWriter writer) =>
            {
                writer.WriteUInt32(serial);
                writer.WriteBool(given);
            }).ConfigureAwait(false);
        }
        catch (Exception error) when (error is DBusExceptionBase or PortalException)
        {
            // Quien pegaba se queda sin texto; no hay nada más que hacer.
        }
    }
}
