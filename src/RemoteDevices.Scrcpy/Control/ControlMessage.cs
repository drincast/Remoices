using System.Buffers.Binary;

namespace RemoteDevices.Scrcpy.Control;

/// <summary>Escribe las órdenes tal como las lee scrcpy 5.1 (ControlMessageReader). Los números van en big-endian.</summary>
internal static class ControlMessage
{
    private const byte InjectTouch = 2;
    private const byte InjectScroll = 3;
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
