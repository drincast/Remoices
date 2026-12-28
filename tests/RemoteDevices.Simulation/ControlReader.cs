using System.Buffers.Binary;
using System.Text;

namespace RemoteDevices.Simulation;

/// <summary>Una orden que recibió el móvil.</summary>
public abstract record PhoneOrder;

/// <param name="Action">0 apoyar, 1 levantar, 2 mover.</param>
public sealed record TouchOrder(int Action, long Finger, int X, int Y, int Width, int Height, double Pressure) : PhoneOrder;

public sealed record ScrollOrder(int X, int Y, int Width, int Height, double Right, double Up) : PhoneOrder;

/// <param name="Action">0 pulsar, 1 soltar.</param>
/// <param name="Key">KEYCODE de Android.</param>
public sealed record KeyOrder(int Action, int Key, int Modifiers) : PhoneOrder;

/// <summary>Atrás, que además enciende la pantalla si está apagada.</summary>
public sealed record BackOrder(int Action) : PhoneOrder;

public sealed record TextOrder(string Text) : PhoneOrder;

/// <param name="Paste">Si además lo pega donde esté el cursor.</param>
public sealed record ClipboardOrder(long Sequence, bool Paste, string Text) : PhoneOrder;

/// <summary>Volver a enviar un fotograma completo.</summary>
public sealed record RefreshOrder : PhoneOrder;

/// <summary>Lee las órdenes byte a byte, igual que ControlMessageReader de scrcpy 5.1.</summary>
internal sealed class ControlReader(Stream stream)
{
    private const int MaxText = 300;
    private const int MaxClipboard = (1 << 18) - 14;
    private readonly byte[] _buffer = new byte[64];

    /// <summary>Devuelve null cuando la app cierra la conexión.</summary>
    public async Task<PhoneOrder?> ReadAsync(CancellationToken cancellation)
    {
        if (await stream.ReadAsync(_buffer.AsMemory(0, 1), cancellation).ConfigureAwait(false) == 0)
        {
            return null;
        }

        switch (_buffer[0])
        {
            case 0:
                await FillAsync(13, cancellation).ConfigureAwait(false);
                return new KeyOrder(_buffer[0], (int)Number(1, 4), (int)Number(9, 4));
            case 1:
                return new TextOrder(await TextAsync(MaxText, cancellation).ConfigureAwait(false));
            case 2:
                await FillAsync(31, cancellation).ConfigureAwait(false);
                (int x, int y, int width, int height) = Point(9);
                return new TouchOrder(
                    _buffer[0], BinaryPrimitives.ReadInt64BigEndian(_buffer.AsSpan(1)), x, y, width, height, Number(21, 2) / 65535.0);
            case 3:
                await FillAsync(20, cancellation).ConfigureAwait(false);
                (x, y, width, height) = Point(0);
                return new ScrollOrder(x, y, width, height, Steps(12), Steps(14));
            case 4:
                await FillAsync(1, cancellation).ConfigureAwait(false);
                return new BackOrder(_buffer[0]);
            case 9:
                await FillAsync(9, cancellation).ConfigureAwait(false);
                (long sequence, bool paste) = (BinaryPrimitives.ReadInt64BigEndian(_buffer), _buffer[8] != 0);
                return new ClipboardOrder(sequence, paste, await TextAsync(MaxClipboard, cancellation).ConfigureAwait(false));
            case 17:
                return new RefreshOrder();
            default:
                throw new InvalidDataException($"Unknown event type: {_buffer[0]}"); // el programa real también termina
        }
    }

    private async Task<string> TextAsync(int max, CancellationToken cancellation)
    {
        await FillAsync(4, cancellation).ConfigureAwait(false);
        int length = (int)Number(0, 4);
        if (length < 0 || length > max)
        {
            throw new InvalidDataException($"Invalid text length: {length}");
        }

        byte[] text = new byte[length];
        await stream.ReadExactlyAsync(text, cancellation).ConfigureAwait(false);
        return Encoding.UTF8.GetString(text);
    }

    private async Task FillAsync(int count, CancellationToken cancellation) =>
        await stream.ReadExactlyAsync(_buffer.AsMemory(0, count), cancellation).ConfigureAwait(false);

    private (int X, int Y, int Width, int Height) Point(int from) =>
        ((int)Number(from, 4), (int)Number(from + 4, 4), (int)Number(from + 8, 2), (int)Number(from + 10, 2));

    private long Number(int from, int size) =>
        size == 2 ? BinaryPrimitives.ReadUInt16BigEndian(_buffer.AsSpan(from)) : BinaryPrimitives.ReadInt32BigEndian(_buffer.AsSpan(from));

    private double Steps(int from) => BinaryPrimitives.ReadInt16BigEndian(_buffer.AsSpan(from)) / 32768.0 * 16;
}
