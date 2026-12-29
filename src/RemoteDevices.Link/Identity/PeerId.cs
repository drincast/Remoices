using System.Security.Cryptography;

namespace RemoteDevices.Link.Identity;

/// <summary>
/// Huella de la clave pública de un PC (SHA-256 en hexadecimal). Es lo único que lo identifica: ni el nombre ni la
/// dirección sirven, porque cualquiera puede copiarlos.
/// </summary>
public readonly record struct PeerId
{
    private const int HashLength = 32;

    private readonly string? _value;

    private PeerId(string value) => _value = value;

    public string Value => _value ?? string.Empty;

    public static PeerId FromPublicKey(ReadOnlySpan<byte> subjectPublicKeyInfo) =>
        new(Convert.ToHexStringLower(SHA256.HashData(subjectPublicKeyInfo)));

    public static bool TryParse(string? text, out PeerId id)
    {
        bool valid = text is { Length: HashLength * 2 } && text.All(char.IsAsciiHexDigit);
        id = valid ? new PeerId(text!.ToLowerInvariant()) : default;
        return valid;
    }

    public override string ToString() => Value;
}
