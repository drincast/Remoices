using System.Buffers.Binary;

namespace RemoteDevices.Agent.Linux.PipeWire;

/// <summary>
/// Los mensajes con los que PipeWire acuerda el formato. Su biblioteca solo los arma con macros de C, así que aquí se escriben a
/// mano: cada valor lleva su largo y su tipo, y ocupa un múltiplo de 8 bytes.
/// </summary>
internal static class Pod
{
    public const uint FormatObject = 0x40003;
    public const uint BuffersObject = 0x40004;
    public const uint MetaObject = 0x40005;

    public const uint EnumFormat = 3;
    public const uint Format = 4;
    public const uint Buffers = 5;
    public const uint Meta = 6;

    private const uint IdType = 3;
    private const uint IntType = 4;
    private const uint RectangleType = 10;
    private const uint FractionType = 11;
    private const uint ObjectType = 15;
    private const uint ChoiceType = 19;

    private const uint RangeChoice = 1;
    private const uint EnumChoice = 3;
    private const uint FlagsChoice = 4;

    private const int Header = 8;
    private const int PropertyHeader = 8;
    private const int ChoiceHeader = 8;

    public static byte[] Object(uint type, uint id, params (uint Key, byte[] Value)[] properties)
    {
        byte[] body = [.. Bytes(type), .. Bytes(id), .. properties.SelectMany(property => (byte[])[.. Bytes(property.Key), .. Bytes(0), .. property.Value])];
        return Value(ObjectType, body);
    }

    public static byte[] Id(uint value) => Value(IdType, Bytes(value));

    public static byte[] Int(int value) => Value(IntType, Bytes((uint)value));

    /// <summary>Cualquiera de ellos. El primero es el preferido.</summary>
    public static byte[] AnyId(params uint[] values) =>
        Choice(EnumChoice, IdType, 4, [.. Bytes(values[0]), .. values.SelectMany(Bytes)]);

    public static byte[] IntRange(int preferred, int minimum, int maximum) =>
        Choice(RangeChoice, IntType, 4, [.. Bytes((uint)preferred), .. Bytes((uint)minimum), .. Bytes((uint)maximum)]);

    public static byte[] IntFlags(int flags) => Choice(FlagsChoice, IntType, 4, Bytes((uint)flags));

    public static byte[] SizeRange((uint Width, uint Height) preferred, (uint Width, uint Height) minimum, (uint Width, uint Height) maximum) =>
        Choice(RangeChoice, RectangleType, 8, [.. Bytes(preferred), .. Bytes(minimum), .. Bytes(maximum)]);

    public static byte[] FractionRange((uint Over, uint Under) preferred, (uint Over, uint Under) minimum, (uint Over, uint Under) maximum) =>
        Choice(RangeChoice, FractionType, 8, [.. Bytes(preferred), .. Bytes(minimum), .. Bytes(maximum)]);

    /// <summary>Largo total, contando la cabecera, de lo que empieza ahí.</summary>
    public static int Length(ReadOnlySpan<byte> pod) => Header + (int)ReadU32(pod, 0);

    /// <summary>Busca una propiedad de un objeto y da su valor, o vacío si no está. Una lista de opciones da la primera.</summary>
    public static ReadOnlySpan<byte> Find(ReadOnlySpan<byte> pod, uint key)
    {
        if (pod.Length < Header + 8 || ReadU32(pod, 4) != ObjectType || ReadU32(pod, 0) < 8 || ReadU32(pod, 0) > pod.Length - Header)
        {
            return [];
        }

        ReadOnlySpan<byte> properties = pod[(Header + 8)..Length(pod)];
        while (properties.Length >= PropertyHeader + Header)
        {
            ReadOnlySpan<byte> value = properties[PropertyHeader..];
            int length = (int)ReadU32(value, 0);
            if (length < 0 || length > value.Length - Header)
            {
                return [];
            }

            if (ReadU32(properties, 0) == key)
            {
                ReadOnlySpan<byte> body = value.Slice(Header, length);
                return ReadU32(value, 4) == ChoiceType && length > ChoiceHeader + Header ? body[(ChoiceHeader + Header)..] : body;
            }

            properties = properties[Math.Min(properties.Length, PropertyHeader + Header + Padded(length))..];
        }

        return [];
    }

    public static uint ReadU32(ReadOnlySpan<byte> bytes, int place) => BinaryPrimitives.ReadUInt32LittleEndian(bytes[place..]);

    private static byte[] Choice(uint kind, uint childType, int childSize, byte[] values) =>
        Value(ChoiceType, [.. Bytes(kind), .. Bytes(0), .. Bytes((uint)childSize), .. Bytes(childType), .. values]);

    private static byte[] Value(uint type, byte[] body)
    {
        var pod = new byte[Header + Padded(body.Length)];
        BinaryPrimitives.WriteUInt32LittleEndian(pod, (uint)body.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(pod.AsSpan(4), type);
        body.CopyTo(pod, Header);
        return pod;
    }

    private static int Padded(int length) => (length + 7) & ~7;

    private static byte[] Bytes(uint value)
    {
        var bytes = new byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
        return bytes;
    }

    private static byte[] Bytes((uint First, uint Second) pair) => [.. Bytes(pair.First), .. Bytes(pair.Second)];
}
