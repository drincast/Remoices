using System.Security.Cryptography;

namespace RemoteDevices.Link.Pairing;

/// <summary>Código de ocho cifras que se lee en un PC y se escribe en el otro.</summary>
public static class PairingCode
{
    public const int Length = 8;

    public static string Create() => RandomNumberGenerator.GetString("0123456789", Length);

    /// <summary>En dos grupos, más fácil de copiar a mano.</summary>
    public static string Display(string code)
    {
        ArgumentNullException.ThrowIfNull(code);
        return $"{code[..(Length / 2)]} {code[(Length / 2)..]}";
    }

    /// <summary>Quita los espacios que la persona haya escrito. Nada si no son ocho cifras.</summary>
    public static string? Parse(string? typed)
    {
        string digits = string.Concat((typed ?? string.Empty).Where(c => !char.IsWhiteSpace(c) && c != '-'));
        return digits.Length == Length && digits.All(char.IsAsciiDigit) ? digits : null;
    }
}
