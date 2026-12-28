using System.Buffers.Binary;
using System.Text;

namespace RemoteDevices.Scrcpy.Control;

/// <summary>Escribe las órdenes tal como las lee scrcpy 5.1 (ControlMessageReader). Los números van en big-endian.</summary>
internal static class ControlMessage
{
    private const byte InjectKey = 0;
    private const byte InjectText = 1;
    private const byte InjectTouch = 2;
    private const byte InjectScroll = 3;
    private const byte BackOrScreenOn = 4;
    private const byte SetClipboard = 9;
    private const byte ResetVideo = 17;
    private const int KeySize = 14;

    /// <summary>Texto más largo que scrcpy acepta en el portapapeles, en bytes.</summary>
    public const int MaxClipboard = (1 << 18) - 14;
    private const int PointSize = 12;
    private const double MaxScroll = 16;

    // Con este número el móvil trata al puntero como un dedo. Los números negativos los reserva scrcpy.
    private const long GenericFinger = -2;

    public static byte[] Touch(TouchAction action, int finger, ScreenPoint point)
    {
        byte[] message = new byte[2 + sizeof(long) + PointSize + 10]; // los botones del final quedan en cero: es un dedo
        message[0] = InjectTouch;
        message[1] = (byte)action;
        BinaryPrimitives.WriteInt64BigEndian(message.AsSpan(2), finger == 0 ? GenericFinger : finger);
        Write(message.AsSpan(10), point);
        BinaryPrimitives.WriteUInt16BigEndian(message.AsSpan(22), action == TouchAction.Up ? (ushort)0 : ushort.MaxValue); // presión
        return message;
    }

    public static byte[] Scroll(ScreenPoint point, double right, double up)
    {
        byte[] message = new byte[1 + PointSize + 8];
        message[0] = InjectScroll;
        Write(message.AsSpan(1), point);
        BinaryPrimitives.WriteInt16BigEndian(message.AsSpan(13), Fraction(right));
        BinaryPrimitives.WriteInt16BigEndian(message.AsSpan(15), Fraction(up));
        return message;
    }

    /// <summary>Pulsar y soltar van juntos, para que ninguna tecla quede hundida.</summary>
    public static byte[] Press(PhoneKey key, PhoneModifiers modifiers)
    {
        const byte Down = 0;
        const byte Up = 1;
        if (key == PhoneKey.Back)
        {
            return [BackOrScreenOn, Down, BackOrScreenOn, Up];
        }

        byte[] message = new byte[2 * KeySize]; // la cuenta de repeticiones queda en cero
        foreach (byte action in (ReadOnlySpan<byte>)[Down, Up])
        {
            Span<byte> half = message.AsSpan(action * KeySize, KeySize);
            half[0] = InjectKey;
            half[1] = action;
            BinaryPrimitives.WriteInt32BigEndian(half[2..], (int)key);
            BinaryPrimitives.WriteInt32BigEndian(half[10..], (int)modifiers);
        }

        return message;
    }

    /// <summary>El móvil vuelve a empezar el video, con un fotograma completo.</summary>
    public static byte[] Refresh() => [ResetVideo];

    public static byte[] Type(string text) => [InjectText, .. WithLength(text)];

    /// <summary>Cambia el portapapeles del móvil y lo pega donde esté el cursor.</summary>
    public static byte[] Paste(string text)
    {
        const byte ThenPaste = 1;
        return [SetClipboard, .. new byte[sizeof(long)], ThenPaste, .. WithLength(text)]; // sin número: no hace falta que confirme
    }

    private static byte[] WithLength(string text)
    {
        byte[] result = new byte[sizeof(int) + Encoding.UTF8.GetByteCount(text)];
        BinaryPrimitives.WriteInt32BigEndian(result, result.Length - sizeof(int));
        Encoding.UTF8.GetBytes(text, result.AsSpan(sizeof(int)));
        return result;
    }

    private static void Write(Span<byte> target, ScreenPoint point)
    {
        BinaryPrimitives.WriteInt32BigEndian(target, point.X);
        BinaryPrimitives.WriteInt32BigEndian(target[4..], point.Y);
        BinaryPrimitives.WriteUInt16BigEndian(target[8..], (ushort)point.Width);
        BinaryPrimitives.WriteUInt16BigEndian(target[10..], (ushort)point.Height);
    }

    /// <summary>El móvil lee la rueda como una fracción de 16 pasos.</summary>
    private static short Fraction(double steps) =>
        (short)Math.Clamp(Math.Round(steps / MaxScroll * 32768), short.MinValue, short.MaxValue);
}
