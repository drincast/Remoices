namespace RemoteDevices.Link.Messages.Screen;

/// <summary>Dibujo del puntero. Viaja aparte de la imagen, para que se mueva sin esperar al video.</summary>
/// <param name="Width">Ancho.</param>
/// <param name="Height">Alto.</param>
/// <param name="HotX">Columna del punto que señala.</param>
/// <param name="HotY">Fila del punto que señala.</param>
/// <param name="Pixels">BGRA con la transparencia ya aplicada a cada color.</param>
public sealed record CursorShape(int Width, int Height, int HotX, int HotY, ReadOnlyMemory<byte> Pixels)
{
    /// <summary>Más grande no se envía.</summary>
    public const int MaximumSide = 256;

    public ReadOnlyMemory<byte> Write() =>
        new PayloadWriter().I32(Width).I32(Height).I32(HotX).I32(HotY).Raw(Pixels.Span).Written;

    public static CursorShape Read(Message message)
    {
        PayloadReader reader = message.Read();
        int width = reader.I32(1, MaximumSide);
        int height = reader.I32(1, MaximumSide);
        int hotX = reader.I32(0, width - 1);
        int hotY = reader.I32(0, height - 1);
        int length = reader.Rest().Length;
        return length == width * height * 4
            ? new CursorShape(width, height, hotX, hotY, message.Payload[^length..])
            : throw PayloadReader.Malformed();
    }
}

/// <summary>Dónde está el puntero, contado desde la esquina de la pantalla que se ve y en sus píxeles.</summary>
/// <param name="IsVisible">Está en esa pantalla y el programa de turno no lo esconde.</param>
/// <param name="X">Columna.</param>
/// <param name="Y">Fila.</param>
/// <param name="ScreenWidth">Ancho de la pantalla, para pasarlo al tamaño del video.</param>
/// <param name="ScreenHeight">Alto de la pantalla.</param>
public readonly record struct CursorPosition(bool IsVisible, int X, int Y, int ScreenWidth, int ScreenHeight)
{
    public ReadOnlyMemory<byte> Write() =>
        new PayloadWriter().Flag(IsVisible).I32(X).I32(Y).I32(ScreenWidth).I32(ScreenHeight).Written;

    public static CursorPosition Read(Message message)
    {
        PayloadReader reader = message.Read();
        var position = new CursorPosition(
            reader.Flag(), reader.I32(), reader.I32(), reader.I32(1, short.MaxValue), reader.I32(1, short.MaxValue));
        reader.End();
        return position;
    }
}
