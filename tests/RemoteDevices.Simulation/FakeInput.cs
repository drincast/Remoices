using System.Collections.Concurrent;

namespace RemoteDevices.Simulation;

/// <summary>Lo que la app le hace al móvil simulado.</summary>
public sealed class FakeInput
{
    private const int CopyKey = 31;
    private const int PasteKey = 50;
    private const int Ctrl = 0x1000;

    private readonly ConcurrentQueue<PhoneOrder> _orders = new();

    /// <summary>Llega cada orden que el móvil acepta.</summary>
    public event Action<PhoneOrder>? Received;

    /// <summary>Órdenes que el móvil aceptó, en orden.</summary>
    public IReadOnlyList<PhoneOrder> Orders => [.. _orders];

    /// <summary>Se copió algo en el propio móvil.</summary>
    internal event Action<string>? Copied;

    /// <summary>Órdenes que descartó, como un toque sobre una imagen que ya cambió de tamaño.</summary>
    public int Ignored { get; private set; }

    /// <summary>El cuadro de texto donde está el cursor del móvil.</summary>
    public FakeTextField Field { get; } = new();

    /// <summary>Lo que hay en el portapapeles del móvil.</summary>
    public string Clipboard { get; private set; } = "";

    /// <summary>La persona copia un texto en el móvil, por ejemplo desde un chat.</summary>
    public void Copy(string text)
    {
        Clipboard = text;
        Copied?.Invoke(text);
    }

    /// <summary>Atiende una orden, con lo que el programa del móvil escribe al hacerlo.</summary>
    internal IReadOnlyList<string> Apply(PhoneOrder order, Recording screen)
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
            return [];
        }

        List<string> output = [];
        switch (order)
        {
            case KeyOrder { Action: 0, Key: CopyKey, Modifiers: Ctrl }:
                Copy(Field.Text); // como si estuviera todo seleccionado
                break;
            case KeyOrder { Action: 0, Key: PasteKey, Modifiers: Ctrl }:
                Field.Paste(Clipboard);
                break;
            case KeyOrder { Action: 0 } key:
                Field.Press(key.Key);
                break;
            case TextOrder typed:
                output.AddRange(typed.Text.Where(c => !Field.Type(c)).Select(c => $"[server] WARN: Could not inject char u+{(int)c:x4}"));
                break;
            case ClipboardOrder clipboard:
                Clipboard = clipboard.Text;
                output.Add("[server] INFO: Device clipboard set");
                if (clipboard.Paste)
                {
                    Field.Paste(Clipboard);
                }

                break;
        }

        _orders.Enqueue(order);
        Received?.Invoke(order);
        return output;
    }
}
