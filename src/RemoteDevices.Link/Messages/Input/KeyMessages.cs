namespace RemoteDevices.Link.Messages.Input;

/// <summary>Una tecla bajó o subió. Si se mantiene pulsada llega varias veces abajo, como en cualquier teclado.</summary>
/// <param name="Key">Qué tecla, o <see cref="RemoteKey.Character"/>.</param>
/// <param name="Character">El signo de la tecla, sin contar las que se mantienen: Ctrl+C manda «c». Si no aplica, 0.</param>
/// <param name="IsDown">Bajó.</param>
/// <param name="Held">Las demás teclas que se mantienen. Va en cada mensaje para que ninguna quede pegada.</param>
public sealed record KeyChange(RemoteKey Key, char Character, bool IsDown, HeldKeys Held)
{
    public ReadOnlyMemory<byte> Write() =>
        new PayloadWriter().Byte((byte)Key).U16(Character).Flag(IsDown).Byte((byte)Held).Written;

    public static KeyChange Read(Message message)
    {
        PayloadReader reader = message.Read();
        var change = new KeyChange(reader.Enum<RemoteKey>(), (char)reader.U16(), reader.Flag(), reader.Flags(HeldKeys.All));
        reader.End();
        bool valid = change.Key == RemoteKey.Character
            ? !char.IsControl(change.Character) && !char.IsSurrogate(change.Character)
            : change.Character == 0;
        return valid ? change : throw PayloadReader.Malformed();
    }
}

/// <summary>Texto que escribió el teclado del visor, ya con sus acentos.</summary>
public sealed record TypedText(string Text)
{
    /// <summary>En bytes. Lo largo se pega con el portapapeles, no se escribe.</summary>
    public const int MaximumBytes = 1024;

    public ReadOnlyMemory<byte> Write() => new PayloadWriter().Text(Text).Written;

    public static TypedText Read(Message message)
    {
        PayloadReader reader = message.Read();
        string text = reader.Text(MaximumBytes);
        reader.End();
        return text.Any(char.IsControl) ? throw PayloadReader.Malformed() : new TypedText(text);
    }
}

/// <summary>Si el otro PC acepta que lo manejen ahora mismo.</summary>
public enum InputState : byte
{
    Ready = 1,

    /// <summary>La ventana activa corre como administrador y el sistema no deja tocarla.</summary>
    Elevated = 2,

    /// <summary>El sistema no aceptó lo que se le mandó.</summary>
    Refused = 3,

    /// <summary>Ese PC solo deja ver.</summary>
    ViewOnly = 4,
}

public sealed record InputStateChanged(InputState State)
{
    public ReadOnlyMemory<byte> Write() => new PayloadWriter().Byte((byte)State).Written;

    public static InputStateChanged Read(Message message)
    {
        PayloadReader reader = message.Read();
        var changed = new InputStateChanged(reader.Enum<InputState>());
        reader.End();
        return changed;
    }
}
