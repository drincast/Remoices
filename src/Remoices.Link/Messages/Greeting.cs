using Remoices.Link.Identity;

namespace Remoices.Link.Messages;

public enum HelloIntent : byte
{
    Connect = 1,
    Pair = 2,
}

/// <summary>Primer mensaje del visor.</summary>
public sealed record Hello(HelloIntent Intent, string Name)
{
    /// <summary>Cambia cuando dos versiones ya no se entienden. La 2 agregó el portapapeles y los archivos; la 3, los móviles y el nombre Remoices.</summary>
    public const ushort ProtocolVersion = 3;

    public ReadOnlyMemory<byte> Write() =>
        new PayloadWriter().U16(ProtocolVersion).Byte((byte)Intent).Text(Name).Written;

    public static Hello Read(Message message)
    {
        PayloadReader reader = message.Read();
        if (reader.U16() != ProtocolVersion)
        {
            // Lo que sigue puede tener otra forma en otra versión.
            throw new LinkException(LinkProblem.Version, "El otro PC usa otra versión de Remoices.");
        }

        var hello = new Hello(reader.Enum<HelloIntent>(), PeerName.Clean(reader.Text(PeerName.MaximumBytes)));
        reader.End();
        return hello;
    }
}

/// <summary>El agente deja entrar.</summary>
public sealed record Welcome(string Name)
{
    public ReadOnlyMemory<byte> Write() => new PayloadWriter().Text(Name).Written;

    public static Welcome Read(Message message)
    {
        PayloadReader reader = message.Read();
        var welcome = new Welcome(PeerName.Clean(reader.Text(PeerName.MaximumBytes)));
        reader.End();
        return welcome;
    }
}

/// <summary>Qué clase de equipo comparte su pantalla.</summary>
public enum DeviceKind : byte
{
    /// <summary>Un PC. No lo dice nadie: es lo que se entiende mientras no llegue otra cosa.</summary>
    Computer = 0,

    /// <summary>Un móvil con la app. No tiene portapapeles ni archivos, y se toca con botones propios.</summary>
    Phone = 1,
}

/// <summary>Lo primero que manda un móvil después de dejar entrar, antes que cualquier otro mensaje.</summary>
public sealed record DeviceKindTold(DeviceKind Kind)
{
    public ReadOnlyMemory<byte> Write() => new PayloadWriter().Byte((byte)Kind).Written;

    public static DeviceKindTold Read(Message message)
    {
        PayloadReader reader = message.Read();
        var told = new DeviceKindTold(reader.Enum<DeviceKind>());
        reader.End();
        return told;
    }
}

/// <summary>El agente no deja entrar, y por qué. No dice nada más a quien no está emparejado.</summary>
public sealed record Refused(LinkProblem Problem)
{
    public ReadOnlyMemory<byte> Write() => new PayloadWriter().Byte((byte)Problem).Written;

    public static Refused Read(Message message)
    {
        PayloadReader reader = message.Read();
        LinkProblem problem = reader.Enum<LinkProblem>();
        reader.End();
        return new Refused(problem);
    }
}
