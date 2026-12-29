namespace RemoteDevices.Link.Messages;

/// <summary>Un mensaje ya separado del resto. El contenido todavía no está revisado.</summary>
public readonly record struct Message(MessageType Type, ReadOnlyMemory<byte> Payload)
{
    public PayloadReader Read() => new(Payload.Span);
}
