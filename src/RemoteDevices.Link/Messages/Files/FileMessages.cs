namespace RemoteDevices.Link.Messages.Files;

/// <summary>Quien envía dice qué archivo quiere mandar, y espera a que lo acepten.</summary>
/// <param name="Id">Lo pone quien envía. Cada uno es mayor que el anterior.</param>
/// <param name="Name">Como lo dice el otro PC: hay que limpiarlo antes de usarlo.</param>
/// <param name="Size">En bytes.</param>
public sealed record FileOffer(int Id, string Name, long Size)
{
    public const int MaximumNameBytes = 1024;

    public ReadOnlyMemory<byte> Write() => new PayloadWriter().I32(Id).I64(Size).Text(Name).Written;

    public static FileOffer Read(Message message)
    {
        PayloadReader reader = message.Read();
        int id = reader.I32(1, int.MaxValue);
        long size = reader.I64();
        var offer = new FileOffer(id, reader.Text(MaximumNameBytes), size);
        reader.End();
        return size >= 0 ? offer : throw PayloadReader.Malformed();
    }

    // El nombre de un archivo también es asunto de la persona, no del registro.
    public override string ToString() => $"{nameof(FileOffer)} {Id} ({Size})";
}

/// <summary>El siguiente trozo. Los datos van detrás, hasta el final del mensaje.</summary>
public static class FileChunk
{
    /// <summary>Pequeño, para que un movimiento del ratón no tenga que esperar detrás de un trozo largo.</summary>
    public const int MaximumBytes = 64 * 1024;

    /// <summary>Lo que puede ir de camino sin que el otro haya dicho que ya lo guardó.</summary>
    public const int Window = 8 * MaximumBytes;

    public static ReadOnlyMemory<byte> Header(int id) => new PayloadWriter().I32(id).Written;

    public static (int Id, ReadOnlyMemory<byte> Data) Read(Message message)
    {
        PayloadReader reader = message.Read();
        int id = reader.I32(1, int.MaxValue);
        int length = reader.Rest().Length;
        return length is > 0 and <= MaximumBytes ? (id, message.Payload[^length..]) : throw PayloadReader.Malformed();
    }
}

/// <summary>Quien envía se arrepintió, o ya no puede leer el archivo.</summary>
public sealed record FileCancel(int Id)
{
    public ReadOnlyMemory<byte> Write() => new PayloadWriter().I32(Id).Written;

    public static FileCancel Read(Message message)
    {
        PayloadReader reader = message.Read();
        var cancel = new FileCancel(reader.I32(1, int.MaxValue));
        reader.End();
        return cancel;
    }
}

/// <summary>Cuánto lleva guardado quien recibe. El primero, con cero, dice que lo acepta.</summary>
public sealed record FileReceived(int Id, long Bytes)
{
    public ReadOnlyMemory<byte> Write() => new PayloadWriter().I32(Id).I64(Bytes).Written;

    public static FileReceived Read(Message message)
    {
        PayloadReader reader = message.Read();
        var received = new FileReceived(reader.I32(1, int.MaxValue), reader.I64());
        reader.End();
        return received.Bytes >= 0 ? received : throw PayloadReader.Malformed();
    }
}

/// <summary>El archivo llegó entero.</summary>
/// <param name="Id">Cuál.</param>
/// <param name="Name">Cómo quedó, que puede no ser el nombre que tenía.</param>
public sealed record FileSaved(int Id, string Name)
{
    public ReadOnlyMemory<byte> Write() => new PayloadWriter().I32(Id).Text(Name).Written;

    public static FileSaved Read(Message message)
    {
        PayloadReader reader = message.Read();
        var saved = new FileSaved(reader.I32(1, int.MaxValue), reader.Text(FileOffer.MaximumNameBytes));
        reader.End();
        return saved;
    }

    public override string ToString() => $"{nameof(FileSaved)} {Id}";
}

/// <summary>Por qué un archivo no llegó.</summary>
public enum FileProblem : byte
{
    /// <summary>La persona del otro PC no lo quiso.</summary>
    Declined = 1,

    NoSpace = 2,

    /// <summary>No se pudo guardar allí.</summary>
    Failed = 3,
}

/// <summary>Quien recibe no lo quiere, o no puede seguir.</summary>
public sealed record FileRefuse(int Id, FileProblem Problem)
{
    public ReadOnlyMemory<byte> Write() => new PayloadWriter().I32(Id).Byte((byte)Problem).Written;

    public static FileRefuse Read(Message message)
    {
        PayloadReader reader = message.Read();
        var refuse = new FileRefuse(reader.I32(1, int.MaxValue), reader.Enum<FileProblem>());
        reader.End();
        return refuse;
    }
}
