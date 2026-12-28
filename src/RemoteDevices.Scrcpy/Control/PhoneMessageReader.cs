using System.Buffers.Binary;
using System.Text;

namespace RemoteDevices.Scrcpy.Control;

/// <summary>Lee lo que el móvil cuenta por la conexión de control, tal como lo escribe scrcpy 5.1 (DeviceMessageWriter).</summary>
internal static class PhoneMessageReader
{
    private const byte Clipboard = 0;
    private const byte ClipboardReceived = 1;
    private const int MaxText = (1 << 18) - 5;

    /// <summary>Avisa cada vez que se copia un texto en el móvil. Termina cuando se cierra la conexión.</summary>
    public static async Task ReadAsync(Stream stream, Action<string> copied)
    {
        byte[] header = new byte[1 + sizeof(long)];
        while (await stream.ReadAsync(header.AsMemory(0, 1)).ConfigureAwait(false) == 1)
        {
            switch (header[0])
            {
                case Clipboard:
                    await stream.ReadExactlyAsync(header.AsMemory(1, sizeof(int))).ConfigureAwait(false);
                    int length = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(1));
                    if (length is < 0 or > MaxText)
                    {
                        throw new InvalidDataException($"El móvil anunció un texto de {length} bytes.");
                    }

                    byte[] text = new byte[length];
                    await stream.ReadExactlyAsync(text).ConfigureAwait(false);
                    copied(Encoding.UTF8.GetString(text));
                    break;
                case ClipboardReceived:
                    await stream.ReadExactlyAsync(header.AsMemory(1, sizeof(long))).ConfigureAwait(false);
                    break;
                default:
                    throw new InvalidDataException($"El móvil envió un mensaje desconocido: {header[0]}.");
            }
        }
    }
}
