using System.Collections.Concurrent;
using System.Globalization;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Text;

namespace RemoteDevices.Simulation;

/// <summary>
/// Hace de servidor adb del PC con móviles simulados. Permite probar en cualquier equipo,
/// sin instalar adb. Las respuestas se comparan con las del adb real en RealAdbTests.
/// </summary>
public sealed class FakeAdbServer(int port = 0) : TcpServer(port)
{
    private readonly Lock _gate = new();
    private readonly List<(string Serial, FakePhone Phone)> _phones = [];
    private readonly List<FakeWireless> _nearby = [];
    private readonly ConditionalWeakTable<FakePhone, CancellationTokenSource> _cables = [];
    private readonly ConcurrentDictionary<int, PortForward> _forwards = new();

    private event Action? ListChanged;

    public ICollection<int> ForwardedPorts => _forwards.Keys;

    public void Plug(FakePhone phone)
    {
        ArgumentNullException.ThrowIfNull(phone);
        Add(phone.Serial, phone);
    }

    /// <summary>Pone en la red un móvil con la depuración inalámbrica activada.</summary>
    public void Announce(FakeWireless wireless)
    {
        lock (_gate)
        {
            _nearby.Add(wireless);
        }
    }

    private void Add(string serial, FakePhone phone)
    {
        lock (_gate)
        {
            _phones.Add((serial, phone));
            _cables.AddOrUpdate(phone, new CancellationTokenSource());
        }

        phone.StateChanged += (_, _) => ListChanged?.Invoke();
        ListChanged?.Invoke();
    }

    /// <summary>Desconecta el cable: se corta todo lo que el móvil tenía abierto.</summary>
    public void Unplug(FakePhone phone)
    {
        ArgumentNullException.ThrowIfNull(phone);
        lock (_gate)
        {
            _phones.RemoveAll(p => p.Phone == phone);
        }

        if (_cables.TryGetValue(phone, out CancellationTokenSource? cable))
        {
            cable.Cancel();
        }

        ListChanged?.Invoke();
    }

    protected override async Task ServeAsync(NetworkStream stream, CancellationToken cancellation)
    {
        FakePhone? transport = null;
        while (await ReadRequestAsync(stream, cancellation).ConfigureAwait(false) is { } request)
        {
            if (transport is not null)
            {
                await OpenServiceAsync(transport, request, stream, cancellation).ConfigureAwait(false);
                return;
            }

            switch (request)
            {
                case "host:version":
                    await OkayAsync(stream, "0029", cancellation).ConfigureAwait(false);
                    return;
                case "host:devices-l":
                    await OkayAsync(stream, DescribePhones(), cancellation).ConfigureAwait(false);
                    return;
                case "host:track-devices-l":
                    await TrackAsync(stream, cancellation).ConfigureAwait(false);
                    return;
                case "host:mdns:services":
                    await OkayAsync(stream, string.Concat(Nearby().Select(w => w.Describe())), cancellation).ConfigureAwait(false);
                    return;
                case var _ when request.StartsWith("host:pair:", StringComparison.Ordinal):
                    await OkayAsync(stream, Pair(request["host:pair:".Length..]), cancellation).ConfigureAwait(false);
                    return;
                case var _ when request.StartsWith("host:connect:", StringComparison.Ordinal):
                    await OkayAsync(stream, Connect(request["host:connect:".Length..]), cancellation).ConfigureAwait(false);
                    return;
                case var _ when request.StartsWith("host:disconnect:", StringComparison.Ordinal):
                    await DisconnectAsync(request["host:disconnect:".Length..], stream, cancellation).ConfigureAwait(false);
                    return;
                case var _ when request.StartsWith("host:transport:", StringComparison.Ordinal):
                    transport = await SelectAsync(request["host:transport:".Length..], stream, cancellation).ConfigureAwait(false);
                    if (transport is null)
                    {
                        return;
                    }

                    await stream.WriteAsync("OKAY"u8.ToArray(), cancellation).ConfigureAwait(false);
                    break;
                case var _ when request.StartsWith("host-serial:", StringComparison.Ordinal):
                    await ForwardAsync(request["host-serial:".Length..], stream, cancellation).ConfigureAwait(false);
                    return;
                default:
                    await FailAsync(stream, "unknown host service", cancellation).ConfigureAwait(false);
                    return;
            }
        }
    }

    // Los textos son los del adb real, que contesta OKAY aunque falle.
    private string Pair(string request)
    {
        string code = request[..request.IndexOf(':', StringComparison.Ordinal)];
        string address = request[(code.Length + 1)..];
        if (Nearby().FirstOrDefault(w => w.PairingAddress == address && w.Code is not null) is not { } wireless)
        {
            return "Failed: Unable to start pairing client.";
        }

        string expected = wireless.Code!;
        wireless.Code = null; // El móvil cierra la ventana tras un intento.
        if (code != expected)
        {
            return "Failed: Wrong password or connection was dropped.";
        }

        wireless.IsPaired = true;
        return $"Successfully paired to {address} [guid={wireless.Name}]";
    }

    private string Connect(string target)
    {
        FakeWireless? wireless = Nearby().FirstOrDefault(
            w => w.ConnectAddress == target || (w.IsAnnounced && w.ServiceSerial == target));
        if (wireless is not { IsPaired: true })
        {
            return $"failed to connect to '{target}': Connection refused";
        }

        if (Plugged().Any(p => p.Serial == target))
        {
            return "already connected to " + target;
        }

        Add(target, wireless.Phone);
        return "connected to " + target;
    }

    private async Task DisconnectAsync(string serial, Stream stream, CancellationToken cancellation)
    {
        if (Plugged().FirstOrDefault(p => p.Serial == serial).Phone is not { } phone)
        {
            await FailAsync(stream, $"no such device '{serial}'", cancellation).ConfigureAwait(false);
            return;
        }

        Unplug(phone);
        await OkayAsync(stream, "disconnected " + serial, cancellation).ConfigureAwait(false);
    }

    private FakeWireless[] Nearby()
    {
        lock (_gate)
        {
            return [.. _nearby];
        }
    }

    /// <summary>Atiende un servicio del móvil hasta que termine, se cierre el servidor o se quite el cable.</summary>
    private async Task RunAsync(
        FakePhone phone, Func<Stream, CancellationToken, Task> handler, Stream stream, CancellationToken cancellation)
    {
        CancellationToken cable = _cables.TryGetValue(phone, out CancellationTokenSource? source) ? source.Token : default;
        using var both = CancellationTokenSource.CreateLinkedTokenSource(cancellation, cable);
        await handler(stream, both.Token).ConfigureAwait(false);
    }

    private async Task OpenServiceAsync(FakePhone phone, string service, Stream stream, CancellationToken cancellation)
    {
        if (!phone.TryOpen(service, out Func<Stream, CancellationToken, Task> handler))
        {
            await FailAsync(stream, "closed", cancellation).ConfigureAwait(false);
            return;
        }

        await stream.WriteAsync("OKAY"u8.ToArray(), cancellation).ConfigureAwait(false);
        await RunAsync(phone, handler, stream, cancellation).ConfigureAwait(false);
    }

    private async Task TrackAsync(Stream stream, CancellationToken cancellation)
    {
        using var changed = new SemaphoreSlim(1);
        void Notify() => changed.Release();
        ListChanged += Notify;
        try
        {
            await stream.WriteAsync("OKAY"u8.ToArray(), cancellation).ConfigureAwait(false);
            while (true)
            {
                await changed.WaitAsync(cancellation).ConfigureAwait(false);
                await stream.WriteAsync(WithLength(DescribePhones()), cancellation).ConfigureAwait(false);
            }
        }
        finally
        {
            ListChanged -= Notify;
        }
    }

    private async Task<FakePhone?> SelectAsync(string serial, Stream stream, CancellationToken cancellation)
    {
        FakePhone[] matches = [.. Plugged().Where(p => p.Serial == serial).Select(p => p.Phone)];
        if (matches.Length != 1)
        {
            string problem = matches.Length == 0 ? $"device '{serial}' not found" : "more than one device";
            await FailAsync(stream, problem, cancellation).ConfigureAwait(false);
            return null;
        }

        FakePhone phone = matches[0];

        if (phone.State != FakePhoneState.Online)
        {
            string reason = phone.State == FakePhoneState.Offline ? "device offline" : "device unauthorized.";
            await FailAsync(stream, reason, cancellation).ConfigureAwait(false);
            return null;
        }

        return phone;
    }

    private async Task ForwardAsync(string request, Stream stream, CancellationToken cancellation)
    {
        // <serie>:forward:tcp:0;<destino>  o  <serie>:killforward:tcp:<puerto>
        int forward = request.IndexOf(":forward:tcp:0;", StringComparison.Ordinal);
        if (forward > 0)
        {
            FakePhone? phone = await SelectAsync(request[..forward], stream, cancellation).ConfigureAwait(false);
            if (phone is not null)
            {
                var tunnel = new PortForward(this, phone, request[(forward + ":forward:tcp:0;".Length)..]);
                _forwards[tunnel.Port] = tunnel;
                string port = tunnel.Port.ToString(CultureInfo.InvariantCulture);
                await stream.WriteAsync((byte[])[.. "OKAYOKAY"u8, .. WithLength(port)], cancellation).ConfigureAwait(false);
            }

            return;
        }

        string portText = request[(request.LastIndexOf(':') + 1)..];
        if (_forwards.TryRemove(int.Parse(portText, CultureInfo.InvariantCulture), out PortForward? existing))
        {
            await existing.DisposeAsync().ConfigureAwait(false);
            await stream.WriteAsync("OKAYOKAY"u8.ToArray(), cancellation).ConfigureAwait(false);
        }
        else
        {
            await FailAsync(stream, $"listener 'tcp:{portText}' not found", cancellation).ConfigureAwait(false);
        }
    }

    private (string Serial, FakePhone Phone)[] Plugged()
    {
        lock (_gate)
        {
            return [.. _phones];
        }
    }

    private string DescribePhones()
    {
        var text = new StringBuilder();
        int transport = 1;
        foreach ((string serial, FakePhone phone) in Plugged())
        {
            text.Append(serial.PadRight(22)).Append(' ');
            string usb = serial == phone.Serial ? " usb:1-1" : string.Empty;
            string model = phone.Model.Replace(' ', '_');
            text.Append(phone.State switch
            {
                FakePhoneState.Online => $"device{usb} product:fake model:{model} device:fake",
                FakePhoneState.Unauthorized => "unauthorized" + usb,
                _ => "offline" + usb,
            });
            text.Append(CultureInfo.InvariantCulture, $" transport_id:{transport++}\n");
        }

        return text.ToString();
    }

    private static async Task<string?> ReadRequestAsync(Stream stream, CancellationToken cancellation)
    {
        byte[] header = new byte[4];
        if (await stream.ReadAtLeastAsync(header, 4, throwOnEndOfStream: false, cancellation).ConfigureAwait(false) < 4)
        {
            return null;
        }

        byte[] body = new byte[int.Parse(header, NumberStyles.HexNumber, CultureInfo.InvariantCulture)];
        await stream.ReadExactlyAsync(body, cancellation).ConfigureAwait(false);
        return Encoding.UTF8.GetString(body);
    }

    private static ValueTask OkayAsync(Stream stream, string text, CancellationToken cancellation) =>
        stream.WriteAsync((byte[])[.. "OKAY"u8, .. WithLength(text)], cancellation);

    private static ValueTask FailAsync(Stream stream, string reason, CancellationToken cancellation) =>
        stream.WriteAsync((byte[])[.. "FAIL"u8, .. WithLength(reason)], cancellation);

    private static byte[] WithLength(string text)
    {
        byte[] body = Encoding.UTF8.GetBytes(text);
        return [.. Encoding.ASCII.GetBytes(body.Length.ToString("x4", CultureInfo.InvariantCulture)), .. body];
    }

    private sealed class PortForward(FakeAdbServer server, FakePhone phone, string remote) : TcpServer(0)
    {
        protected override Task ServeAsync(NetworkStream stream, CancellationToken cancellation) =>
            // Como el adb real: si nadie escucha en el móvil, la conexión se abre y se cierra enseguida.
            phone.TryOpen(remote, out Func<Stream, CancellationToken, Task> handler)
                ? server.RunAsync(phone, handler, stream, cancellation)
                : Task.CompletedTask;
    }
}
