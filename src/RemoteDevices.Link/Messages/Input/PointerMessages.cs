using RemoteDevices.Link.Messages.Screen;

namespace RemoteDevices.Link.Messages.Input;

public enum PointerButton : byte
{
    Left = 1,
    Right = 2,
    Middle = 3,
    Back = 4,
    Forward = 5,
}

/// <summary>Un punto de una pantalla, en partes de 65535 para que no dependa del tamaño al que se vea.</summary>
/// <param name="ScreenId">Pantalla que se estaba viendo.</param>
/// <param name="X">0 es la primera columna y 65535 la última.</param>
/// <param name="Y">0 es la primera fila y 65535 la última.</param>
public readonly record struct PointerPlace(string ScreenId, ushort X, ushort Y)
{
    /// <summary>Lo pasa a píxeles de una pantalla de ese tamaño.</summary>
    public (int X, int Y) In(int width, int height) => (Scale(X, width), Scale(Y, height));

    internal static PointerPlace Read(ref PayloadReader reader) =>
        new(reader.Text(ScreenInfo.MaximumText), reader.U16(), reader.U16());

    internal PayloadWriter Write(PayloadWriter writer) => writer.Text(ScreenId).U16(X).U16(Y);

    private static int Scale(ushort part, int size) => (int)Math.Round(part * (size - 1) / (double)ushort.MaxValue);
}

/// <summary>El ratón se movió.</summary>
public sealed record PointerMove(PointerPlace Place, HeldKeys Held)
{
    public ReadOnlyMemory<byte> Write() => Place.Write(new PayloadWriter()).Byte((byte)Held).Written;

    public static PointerMove Read(Message message)
    {
        PayloadReader reader = message.Read();
        var move = new PointerMove(PointerPlace.Read(ref reader), reader.Flags(HeldKeys.All));
        reader.End();
        return move;
    }
}

/// <summary>Un botón bajó o subió en ese punto.</summary>
public sealed record PointerButtonChange(PointerPlace Place, PointerButton Button, bool IsDown, HeldKeys Held)
{
    public ReadOnlyMemory<byte> Write() =>
        Place.Write(new PayloadWriter()).Byte((byte)Button).Flag(IsDown).Byte((byte)Held).Written;

    public static PointerButtonChange Read(Message message)
    {
        PayloadReader reader = message.Read();
        var change = new PointerButtonChange(
            PointerPlace.Read(ref reader), reader.Enum<PointerButton>(), reader.Flag(), reader.Flags(HeldKeys.All));
        reader.End();
        return change;
    }
}

/// <summary>La rueda giró en ese punto.</summary>
/// <param name="Place">Dónde está el puntero.</param>
/// <param name="Right">Hacia la derecha, en partes de <see cref="Step"/>.</param>
/// <param name="Up">Hacia arriba, igual.</param>
/// <param name="Held">Teclas que se mantienen: con Ctrl suele cambiar el tamaño.</param>
public sealed record PointerWheel(PointerPlace Place, int Right, int Up, HeldKeys Held)
{
    /// <summary>Un paso de una rueda normal. Los paneles táctiles mandan partes de un paso.</summary>
    public const int Step = 120;

    /// <summary>Más de esto en un solo mensaje no lo hace una mano.</summary>
    public const int Maximum = Step * 50;

    public ReadOnlyMemory<byte> Write() => Place.Write(new PayloadWriter()).I32(Right).I32(Up).Byte((byte)Held).Written;

    public static PointerWheel Read(Message message)
    {
        PayloadReader reader = message.Read();
        var wheel = new PointerWheel(
            PointerPlace.Read(ref reader), reader.I32(-Maximum, Maximum), reader.I32(-Maximum, Maximum), reader.Flags(HeldKeys.All));
        reader.End();
        return wheel;
    }
}
