using System.Net.Sockets;

namespace RemoteDevices.Scrcpy.Control;

/// <summary>
/// Manda las órdenes en el orden en que se dieron, sin hacer esperar a la ventana. Si el ratón se mueve más
/// rápido de lo que se alcanza a enviar, solo cuenta la última posición: así el dedo no se queda atrás.
/// </summary>
internal sealed class ScrcpyControl : IPhoneControl, IAsyncDisposable
{
    private readonly Lock _gate = new();
    private readonly SemaphoreSlim _waiting = new(0);
    private readonly TcpClient _connection;
    private readonly Task _sending;
    private List<Order> _orders = [];
    private bool _closed;
    private bool _disposed;

    public ScrcpyControl(TcpClient connection)
    {
        connection.NoDelay = true; // cada toque sale enseguida
        _connection = connection;
        _sending = Task.Run(SendAsync);
    }

    public void Touch(TouchAction action, int finger, ScreenPoint point) =>
        Add(new Order(ControlMessage.Touch(action, finger, point), action == TouchAction.Move ? finger : null));

    public void Scroll(ScreenPoint point, double right, double up) => Add(new Order(ControlMessage.Scroll(point, right, up)));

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
                    await stream.WriteAsync(order.Message).ConfigureAwait(false);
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

    /// <param name="Message">Lo que se envía.</param>
    /// <param name="MovedFinger">Dedo que solo se movió, si es eso.</param>
    private readonly record struct Order(byte[] Message, int? MovedFinger = null);
}
