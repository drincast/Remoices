using RemoteDevices.Link.Identity;

namespace RemoteDevices.Link.Messages;

public enum HelloIntent : byte
{
    Connect = 1,
    Pair = 2,
}

/// <summary>Primer mensaje del visor.</summary>
public sealed record Hello(HelloIntent Intent, string Name)
{
    /// <summary>Cambia cuando dos versiones ya no se entienden. La 2 agregó el portapapeles y los archivos.</summary>
    public const ushort ProtocolVersion = 2;

    public ReadOnlyMemory<byte> Write() =>
        new PayloadWriter().U16(ProtocolVersion).Byte((byte)Intent).Text(Name).Written;

    public static Hello Read(Message message)
    {
        PayloadReader reader = message.Read();
        if (reader.U16() != ProtocolVersion)
        {
            // Lo que sigue puede tener otra forma en otra versión.
            throw new LinkException(LinkProblem.Version, "El otro PC usa otra versión de RemoteDevices.");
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
