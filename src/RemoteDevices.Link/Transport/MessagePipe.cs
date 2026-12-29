using System.Buffers.Binary;
using RemoteDevices.Link.Identity;
using RemoteDevices.Link.Messages;

namespace RemoteDevices.Link.Transport;

/// <summary>
/// Parte la conexión en mensajes: un byte de tipo, cuatro de longitud y el contenido. Bloquea el hilo que lo usa; admite
/// un hilo leyendo y otro escribiendo a la vez.
/// </summary>
public sealed class MessagePipe : IDisposable
{
    /// <summary>Mientras no se sabe quién es, nadie puede pedir que se reserve más memoria que esta.</summary>
    public const int GreetingLimit = 4096;

    /// <summary>Con la conexión abierta. Cabe un fotograma clave de una pantalla 4K.</summary>
    public const int SessionLimit = 16 * 1024 * 1024;

    private const int HeaderLength = 5;

    private readonly SecureChannel _channel;
    private readonly byte[] _readHeader = new byte[HeaderLength];
    private readonly byte[] _writeHeader = new byte[HeaderLength];

    public MessagePipe(SecureChannel channel)
    {
        ArgumentNullException.ThrowIfNull(channel);
        _channel = channel;
    }

    /// <summary>Tamaño máximo que se acepta al leer.</summary>
    public int Limit { get; set; } = GreetingLimit;

    /// <summary>Quién está al otro lado.</summary>
    public PeerId Peer => _channel.Peer;

    internal SecureChannel Channel => _channel;

    /// <exception cref="LinkException">La conexión terminó, o el otro mandó algo que no es un mensaje.</exception>
    public Message Read()
    {
        try
        {
            _channel.Stream.ReadExactly(_readHeader);
            uint length = BinaryPrimitives.ReadUInt32LittleEndian(_readHeader.AsSpan(1));
            if (length > (uint)Limit)
            {
                throw PayloadReader.Malformed();
            }

            byte[] payload = length == 0 ? [] : GC.AllocateUninitializedArray<byte>((int)length);
            _channel.Stream.ReadExactly(payload);
            return new Message((MessageType)_readHeader[0], payload);
        }
        catch (Exception error) when (IsBroken(error))
        {
            throw Closed(error);
        }
    }

    /// <summary>Lee un mensaje que debe ser de un tipo dado. Un rechazo se convierte en su error.</summary>
    public Message Expect(MessageType type)
    {
        Message message = Read();
        if (message.Type == MessageType.Refused)
        {
            LinkProblem problem = Refused.Read(message).Problem;
            throw new LinkException(problem, $"El otro PC no dejó entrar: {problem}.");
        }

        return message.Type == type ? message : throw PayloadReader.Malformed();
    }

    public void Write(MessageType type, ReadOnlySpan<byte> payload, ReadOnlySpan<byte> more = default)
    {
        try
        {
            _writeHeader[0] = (byte)type;
            BinaryPrimitives.WriteUInt32LittleEndian(_writeHeader.AsSpan(1), (uint)(payload.Length + more.Length));
            if (payload.Length + more.Length <= 1024)
            {
                // Los mensajes cortos, como un movimiento del ratón, viajan en un solo registro cifrado.
                Span<byte> whole = stackalloc byte[HeaderLength + payload.Length + more.Length];
                _writeHeader.CopyTo(whole);
                payload.CopyTo(whole[HeaderLength..]);
                more.CopyTo(whole[(HeaderLength + payload.Length)..]);
                _channel.Stream.Write(whole);
                return;
            }

            _channel.Stream.Write(_writeHeader);
            _channel.Stream.Write(payload);
            _channel.Stream.Write(more);
        }
        catch (Exception error) when (IsBroken(error))
        {
            throw Closed(error);
        }
    }

    public void Dispose() => _channel.Dispose();

    // Un registro alterado o repetido también llega aquí: TLS lo detecta y da la conexión por rota.
    private static bool IsBroken(Exception error) => error is IOException or ObjectDisposedException or InvalidOperationException;

    private static LinkException Closed(Exception error) => new(LinkProblem.Closed, "Se cortó la conexión con el otro PC.", error);
}
