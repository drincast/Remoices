using System.Text;

namespace RemoteDevices.Link.Messages.Clipboard;

/// <summary>El visor decide si se comparte lo copiado. Antes de decir que sí, el agente ni lo mira.</summary>
public sealed record ClipboardShare(bool IsOn)
{
    public ReadOnlyMemory<byte> Write() => new PayloadWriter().Flag(IsOn).Written;

    public static ClipboardShare Read(Message message)
    {
        PayloadReader reader = message.Read();
        var share = new ClipboardShare(reader.Flag());
        reader.End();
        return share;
    }
}

/// <summary>Texto que se copió en un lado y queda copiado en el otro. Puede ser una contraseña: no se registra nunca.</summary>
/// <param name="Text">Con saltos de línea «\n», sea cual sea el sistema.</param>
public sealed record ClipboardText(string Text)
{
    /// <summary>En bytes. Más que un libro entero, y pasa en un instante por la red de casa.</summary>
    public const int MaximumBytes = 1024 * 1024;

    /// <summary>Lo deja como viaja, o null si no se puede mandar por largo.</summary>
    public static ClipboardText? From(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        // Para casi todos los programas el texto termina en el primer carácter nulo.
        int end = text.IndexOf('\0', StringComparison.Ordinal);
        string clean = (end < 0 ? text : text[..end]).Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        return Encoding.UTF8.GetByteCount(clean) <= MaximumBytes ? new ClipboardText(clean) : null;
    }

    public ReadOnlyMemory<byte> Write() => new PayloadWriter().Text(Text).Written;

    public static ClipboardText Read(Message message)
    {
        PayloadReader reader = message.Read();
        string text = reader.Text(MaximumBytes);
        reader.End();
        return text.Length == 0 || text.Contains('\0', StringComparison.Ordinal) ? throw PayloadReader.Malformed() : new ClipboardText(text);
    }

    // Que no acabe en un registro por descuido.
    public override string ToString() => nameof(ClipboardText);
}

/// <summary>Cómo va el portapapeles del otro PC.</summary>
public enum ClipboardState : byte
{
    Ready = 1,

    /// <summary>Ese escritorio no lo deja compartir, o la persona no lo permitió.</summary>
    Unavailable = 2,

    /// <summary>Lo que se copió allí es demasiado largo, y no se mandó.</summary>
    TooLong = 3,
}

public sealed record ClipboardStateChanged(ClipboardState State)
{
    public ReadOnlyMemory<byte> Write() => new PayloadWriter().Byte((byte)State).Written;

    public static ClipboardStateChanged Read(Message message)
    {
        PayloadReader reader = message.Read();
        var changed = new ClipboardStateChanged(reader.Enum<ClipboardState>());
        reader.End();
        return changed;
    }
}
