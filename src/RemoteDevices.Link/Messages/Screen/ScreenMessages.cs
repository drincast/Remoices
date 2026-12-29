namespace RemoteDevices.Link.Messages.Screen;

/// <summary>Una pantalla del PC controlado.</summary>
/// <param name="Id">Nombre con el que se pide. Solo vale durante la conexión.</param>
/// <param name="Name">Nombre para mostrar.</param>
/// <param name="Width">Ancho en píxeles, o cero si todavía no se sabe.</param>
/// <param name="Height">Alto en píxeles, o cero si todavía no se sabe.</param>
/// <param name="IsPrimary">Es la principal de ese PC.</param>
public sealed record ScreenInfo(string Id, string Name, int Width, int Height, bool IsPrimary)
{
    /// <summary>En bytes, para el nombre y para el identificador.</summary>
    internal const int MaximumText = 256;
}

/// <summary>Las pantallas que hay ahora. Llega al conectar y cada vez que cambian.</summary>
public sealed record ScreenList(IReadOnlyList<ScreenInfo> Screens)
{
    private const int MaximumScreens = 32;
    private const int MaximumSide = 32_768;

    public ReadOnlyMemory<byte> Write()
    {
        PayloadWriter writer = new PayloadWriter().I32(Screens.Count);
        foreach (ScreenInfo screen in Screens)
        {
            writer.Text(screen.Id).Text(screen.Name).I32(screen.Width).I32(screen.Height).Flag(screen.IsPrimary);
        }

        return writer.Written;
    }

    public static ScreenList Read(Message message)
    {
        PayloadReader reader = message.Read();
        var screens = new ScreenInfo[reader.I32(0, MaximumScreens)];
        for (int index = 0; index < screens.Length; index++)
        {
            screens[index] = new ScreenInfo(
                reader.Text(ScreenInfo.MaximumText),
                reader.Text(ScreenInfo.MaximumText),
                reader.I32(0, MaximumSide),
                reader.I32(0, MaximumSide),
                reader.Flag());
        }

        reader.End();
        return new ScreenList(screens);
    }
}

/// <summary>El visor pide ver una pantalla. Si ya veía otra, la cambia.</summary>
/// <param name="ScreenId">Pantalla, o vacío para la principal.</param>
/// <param name="HalfSize">A la mitad de tamaño: gasta menos en los dos PC y en la red.</param>
/// <param name="FramesPerSecond">Máximo de imágenes por segundo.</param>
public sealed record StartScreen(string ScreenId, bool HalfSize, int FramesPerSecond)
{
    public const int MaximumFramesPerSecond = 60;

    public ReadOnlyMemory<byte> Write() => new PayloadWriter().Text(ScreenId).Flag(HalfSize).I32(FramesPerSecond).Written;

    public static StartScreen Read(Message message)
    {
        PayloadReader reader = message.Read();
        var start = new StartScreen(reader.Text(256), reader.Flag(), reader.I32(1, MaximumFramesPerSecond));
        reader.End();
        return start;
    }
}

public enum ScreenState : byte
{
    /// <summary>Se está enviando.</summary>
    Showing = 1,

    /// <summary>El otro PC está preguntando si deja ver la pantalla.</summary>
    AskingPermission = 2,

    /// <summary>El otro PC muestra una pantalla que ningún programa puede ver: bloqueo o permisos de administrador.</summary>
    Protected = 3,

    /// <summary>En el otro PC se dijo que no.</summary>
    Denied = 4,

    /// <summary>No se pudo ver por otro motivo.</summary>
    Failed = 5,
}

/// <summary>Qué pasa con la pantalla cuando no llegan imágenes.</summary>
public sealed record ScreenStateChanged(ScreenState State)
{
    public ReadOnlyMemory<byte> Write() => new PayloadWriter().Byte((byte)State).Written;

    public static ScreenStateChanged Read(Message message)
    {
        PayloadReader reader = message.Read();
        var state = new ScreenStateChanged(reader.Enum<ScreenState>());
        reader.End();
        return state;
    }
}

/// <summary>Una imagen comprimida. El video va al final del mensaje.</summary>
/// <param name="IsKeyFrame">Se puede mostrar sin conocer las anteriores.</param>
/// <param name="Width">Ancho del video.</param>
/// <param name="Height">Alto del video.</param>
/// <param name="Time">Hora de la captura en el reloj del PC controlado.</param>
public readonly record struct ScreenFrame(bool IsKeyFrame, int Width, int Height, long Time)
{
    private const int MaximumSide = 16_384;

    public ReadOnlyMemory<byte> WriteHeader() => new PayloadWriter().Flag(IsKeyFrame).I32(Width).I32(Height).I64(Time).Written;

    public static ScreenFrame Read(Message message, out ReadOnlyMemory<byte> data)
    {
        PayloadReader reader = message.Read();
        var frame = new ScreenFrame(reader.Flag(), reader.I32(2, MaximumSide), reader.I32(2, MaximumSide), reader.I64());
        data = message.Payload[^reader.Rest().Length..];
        return data.IsEmpty ? throw PayloadReader.Malformed() : frame;
    }
}

/// <summary>El visor ya mostró una imagen. Con esto el otro PC sabe si puede mandar más, y cuánto tardan.</summary>
/// <param name="Time">La hora que traía esa imagen.</param>
public readonly record struct ScreenFrameShown(long Time)
{
    public ReadOnlyMemory<byte> Write() => new PayloadWriter().I64(Time).Written;

    public static ScreenFrameShown Read(Message message)
    {
        PayloadReader reader = message.Read();
        var shown = new ScreenFrameShown(reader.I64());
        reader.End();
        return shown;
    }
}
