using System.Buffers.Binary;
using System.Globalization;
using System.Text;

namespace RemoteDevices.Link.Messages;

/// <summary>
/// Lee los campos de un mensaje que viene de fuera. Cada lectura comprueba que haya datos, y un mensaje al que le falte
/// o le sobre algo se rechaza entero.
/// </summary>
public ref struct PayloadReader(ReadOnlySpan<byte> payload)
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private ReadOnlySpan<byte> _rest = payload;

    public byte Byte() => Take(1)[0];

    public bool Flag() => Byte() switch
    {
        0 => false,
        1 => true,
        _ => throw Malformed(),
    };

    public ushort U16() => BinaryPrimitives.ReadUInt16LittleEndian(Take(2));

    public int I32() => BinaryPrimitives.ReadInt32LittleEndian(Take(4));

    public long I64() => BinaryPrimitives.ReadInt64LittleEndian(Take(8));

    /// <summary>Entero que debe estar entre dos valores, incluidos.</summary>
    public int I32(int minimum, int maximum)
    {
        int value = I32();
        return value >= minimum && value <= maximum ? value : throw Malformed();
    }

    public TEnum Enum<TEnum>()
        where TEnum : struct, Enum
    {
        var value = (TEnum)System.Enum.ToObject(typeof(TEnum), Byte());
        return System.Enum.IsDefined(value) ? value : throw Malformed();
    }

    /// <summary>Conjunto de marcas. No puede traer ninguna que no exista.</summary>
    public TEnum Flags<TEnum>(TEnum all)
        where TEnum : struct, Enum
    {
        byte value = Byte();
        return (value & ~Convert.ToInt32(all, CultureInfo.InvariantCulture)) == 0
            ? (TEnum)System.Enum.ToObject(typeof(TEnum), value)
            : throw Malformed();
    }

    public ReadOnlySpan<byte> Bytes(int maximum) => Take(I32(0, maximum));

    public string Text(int maximumBytes)
    {
        try
        {
            return StrictUtf8.GetString(Bytes(maximumBytes));
        }
        catch (DecoderFallbackException)
        {
            throw Malformed();
        }
    }

    /// <summary>Todo lo que queda.</summary>
    public ReadOnlySpan<byte> Rest()
    {
        ReadOnlySpan<byte> rest = _rest;
        _rest = default;
        return rest;
    }

    public readonly void End()
    {
        if (!_rest.IsEmpty)
        {
            throw Malformed();
        }
    }

    internal static LinkException Malformed() => new(LinkProblem.Protocol, "El otro PC mandó un mensaje mal formado.");

    private ReadOnlySpan<byte> Take(int count)
    {
        if (count > _rest.Length)
        {
            throw Malformed();
        }

        ReadOnlySpan<byte> taken = _rest[..count];
        _rest = _rest[count..];
        return taken;
    }
}
