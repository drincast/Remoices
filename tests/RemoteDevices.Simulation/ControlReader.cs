using System.Buffers.Binary;

namespace RemoteDevices.Simulation;

/// <summary>Una orden que recibió el móvil.</summary>
public abstract record PhoneOrder;

/// <param name="Action">0 apoyar, 1 levantar, 2 mover.</param>
public sealed record TouchOrder(int Action, long Finger, int X, int Y, int Width, int Height, double Pressure) : PhoneOrder;

public sealed record ScrollOrder(int X, int Y, int Width, int Height, double Right, double Up) : PhoneOrder;

/// <summary>Lee las órdenes byte a byte, igual que ControlMessageReader de scrcpy 5.1.</summary>
internal sealed class ControlReader(Stream stream)
{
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
            case 2:
                await FillAsync(31, cancellation).ConfigureAwait(false);
                (int x, int y, int width, int height) = Point(9);
                return new TouchOrder(
                    _buffer[0], BinaryPrimitives.ReadInt64BigEndian(_buffer.AsSpan(1)), x, y, width, height, Number(21, 2) / 65535.0);
            case 3:
                await FillAsync(20, cancellation).ConfigureAwait(false);
                (x, y, width, height) = Point(0);
                return new ScrollOrder(x, y, width, height, Steps(12), Steps(14));
            default:
                throw new InvalidDataException($"Unknown event type: {_buffer[0]}"); // el programa real también termina
        }
    }

    private async Task FillAsync(int count, CancellationToken cancellation) =>
        await stream.ReadExactlyAsync(_buffer.AsMemory(0, count), cancellation).ConfigureAwait(false);

    private (int X, int Y, int Width, int Height) Point(int from) =>
        ((int)Number(from, 4), (int)Number(from + 4, 4), (int)Number(from + 8, 2), (int)Number(from + 10, 2));

    private long Number(int from, int size) =>
        size == 2 ? BinaryPrimitives.ReadUInt16BigEndian(_buffer.AsSpan(from)) : BinaryPrimitives.ReadInt32BigEndian(_buffer.AsSpan(from));

    private double Steps(int from) => BinaryPrimitives.ReadInt16BigEndian(_buffer.AsSpan(from)) / 32768.0 * 16;
}
