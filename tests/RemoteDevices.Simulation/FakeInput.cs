using System.Collections.Concurrent;

namespace RemoteDevices.Simulation;

/// <summary>Lo que la app le hace al móvil simulado.</summary>
public sealed class FakeInput
{
    private readonly ConcurrentQueue<PhoneOrder> _orders = new();

    /// <summary>Llega cada orden que el móvil acepta.</summary>
    public event Action<PhoneOrder>? Received;

    /// <summary>Órdenes que el móvil aceptó, en orden.</summary>
    public IReadOnlyList<PhoneOrder> Orders => [.. _orders];

    /// <summary>Órdenes que descartó, como un toque sobre una imagen que ya cambió de tamaño.</summary>
    public int Ignored { get; private set; }

    internal void Apply(PhoneOrder order, Recording screen)
    {
        (int Width, int Height)? seen = order switch
        {
            TouchOrder touch => (touch.Width, touch.Height),
            ScrollOrder scroll => (scroll.Width, scroll.Height),
            _ => null,
        };
        if (seen is { } size && size != (screen.Width, screen.Height))
        {
            Ignored++;
            return;
        }

        _orders.Enqueue(order);
        Received?.Invoke(order);
    }
}
