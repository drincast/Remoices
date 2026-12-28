using System.Diagnostics;
using System.Net.Sockets;

namespace RemoteDevices.Scrcpy.Control;

/// <summary>
/// Manda las órdenes en el orden en que se dieron, sin hacer esperar a la ventana. Si el ratón se mueve más
/// rápido de lo que se alcanza a enviar, solo cuenta la última posición: así el dedo no se queda atrás.
/// </summary>
internal sealed class ScrcpyControl : IPhoneControl, IAsyncDisposable
{
    // Android pega cuando la app del móvil atiende la tecla. Cambiar el portapapeles antes le haría pegar lo nuevo dos veces.
    private static readonly TimeSpan PasteTime = TimeSpan.FromMilliseconds(200);

    // Si otro programa del PC tarda más en entregar lo que copió, el ratón no puede quedarse esperando.
    private static readonly TimeSpan ReadTime = TimeSpan.FromSeconds(2);

    private readonly Lock _gate = new();
    private readonly SemaphoreSlim _waiting = new(0);
    private readonly TcpClient _connection;
    private readonly Task _sending;
    private readonly Task _receiving;
    private List<Order> _orders = [];
    private bool _closed;
    private bool _disposed;

    public ScrcpyControl(TcpClient connection)
    {
        connection.NoDelay = true; // cada toque sale enseguida
        _connection = connection;
        _sending = Task.Run(SendAsync);
        _receiving = Task.Run(ReceiveAsync);
    }

    /// <summary>Se llama con cada texto que se copia en el móvil, si se pidió compartir el portapapeles.</summary>
    public Action<string>? Copied { get; set; }

    public void Touch(TouchAction action, int finger, ScreenPoint point) =>
        Add(new Order(ControlMessage.Touch(action, finger, point), action == TouchAction.Move ? finger : null));

    public void Scroll(ScreenPoint point, double right, double up) => Add(new Order(ControlMessage.Scroll(point, right, up)));

    public void Press(PhoneKey key, PhoneModifiers modifiers = PhoneModifiers.None) =>
        Add(new Order(ControlMessage.Press(key, modifiers)));

    public void Type(string text)
    {
        text = TypedText.Clean(text);
        if (text.Length > 0)
        {
            Add(TypedText.HasKeys(text) ? new Order(ControlMessage.Type(text)) : new Order([], Pasted: Task.FromResult<string?>(text)));
        }
    }

    public void Paste(Task<string?> text) => Add(new Order([], Pasted: text));

    public void Refresh() => Add(new Order(ControlMessage.Refresh()));

    public async ValueTask DisposeAsync()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _closed = _disposed = true;
        }

        _connection.Dispose();
        _waiting.Release();
        await _sending.ConfigureAwait(false);
        await _receiving.ConfigureAwait(false);
        _waiting.Dispose();
    }

    private void Add(Order order)
    {
        lock (_gate)
        {
            if (_closed)
            {
                return;
            }

            if (order.MovedFinger is not null && _orders.Count > 0 && _orders[^1].MovedFinger == order.MovedFinger)
            {
                _orders[^1] = order;
                return;
            }

            _orders.Add(order);
            if (_orders.Count == 1)
            {
                _waiting.Release();
            }
        }
    }

    private async Task SendAsync()
    {
        try
        {
            NetworkStream stream = _connection.GetStream();
            long lastPaste = 0;
            while (true)
            {
                await _waiting.WaitAsync().ConfigureAwait(false);
                List<Order> batch;
                lock (_gate)
                {
                    if (_closed)
                    {
                        return;
                    }

                    (batch, _orders) = (_orders, []);
                }

                foreach (Order order in batch)
                {
                    byte[] message = order.Message;
                    if (order.Pasted is { } pasted)
                    {
                        message = await PasteAsync(pasted).ConfigureAwait(false);
                        TimeSpan wait = lastPaste == 0 ? TimeSpan.Zero : PasteTime - Stopwatch.GetElapsedTime(lastPaste);
                        await Task.Delay(wait > TimeSpan.Zero ? wait : TimeSpan.Zero).ConfigureAwait(false);
                        lastPaste = Stopwatch.GetTimestamp();
                    }

                    await stream.WriteAsync(message).ConfigureAwait(false);
                }
            }
        }
        catch (Exception error) when (error is IOException or ObjectDisposedException or InvalidOperationException)
        {
            // El móvil ya no está. El video se corta al mismo tiempo, y es quien lo cuenta.
            lock (_gate)
            {
                _closed = true;
                _orders = [];
            }
        }
    }

    private async Task ReceiveAsync()
    {
        try
        {
            await PhoneMessageReader.ReadAsync(_connection.GetStream(), text => Copied?.Invoke(text)).ConfigureAwait(false);
        }
        catch (Exception error) when (error is IOException or ObjectDisposedException or InvalidOperationException or InvalidDataException)
        {
            // Se cerró la conexión, o el móvil dijo algo que no se entiende: se sigue sin su portapapeles.
        }
    }

    private static async Task<byte[]> PasteAsync(Task<string?> pasted)
    {
        await ((Task)pasted).WaitAsync(ReadTime).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        string? text = pasted.IsCompletedSuccessfully ? await pasted.ConfigureAwait(false) : "";
        return text switch
        {
            null => ControlMessage.Press(PhoneKey.V, PhoneModifiers.Ctrl),
            "" => [],
            _ => ControlMessage.Paste(text),
        };
    }

    /// <param name="Message">Lo que se envía.</param>
    /// <param name="MovedFinger">Dedo que solo se movió, si es eso.</param>
    /// <param name="Pasted">Texto que se pega, si es eso. Puede que todavía se esté leyendo.</param>
    private readonly record struct Order(byte[] Message, int? MovedFinger = null, Task<string?>? Pasted = null);
}
