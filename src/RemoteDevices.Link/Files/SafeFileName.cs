using System.Globalization;
using System.Text;

namespace RemoteDevices.Link.Files;

/// <summary>
/// Convierte el nombre que da el otro PC en uno que vale en Windows y en Linux, y que no puede salirse de la carpeta ni
/// hacerse pasar por otra cosa.
/// </summary>
public static class SafeFileName
{
    private const int MaximumBytes = 200; // casi todos los discos admiten 255; queda sitio para " (12)"
    private const string Forbidden = "\"*/:<>?\\|";

    // Windows los toma por aparatos, con cualquier extensión, y los dos últimos cambian cómo trata una carpeta o un disco.
    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$", "desktop", "autorun",
    };

    public static string Clean(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        string clean = string.Concat(name.Select(character => IsAllowed(character) ? character : '_'));

        // Windows quita los puntos y espacios del final, así que «NUL .» sería «NUL».
        clean = clean.Trim().TrimEnd('.', ' ');
        if (clean.Length == 0)
        {
            return "archivo";
        }

        if (IsReserved(clean[..(clean.IndexOf('.', StringComparison.Ordinal) is var dot && dot < 0 ? clean.Length : dot)].TrimEnd()))
        {
            clean = "_" + clean;
        }

        return Shorten(clean);
    }

    /// <summary>"foto.jpg", "foto (1).jpg", "foto (2).jpg"…</summary>
    public static string Numbered(string name, int number) => number == 0
        ? name
        : string.Create(CultureInfo.InvariantCulture, $"{Path.GetFileNameWithoutExtension(name)} ({number}){Path.GetExtension(name)}");

    private static bool IsAllowed(char character) =>
        !char.IsControl(character) && !Forbidden.Contains(character, StringComparison.Ordinal) && !TurnsTextAround(character);

    /// <summary>Con estos signos, que no se ven, «fotogpj.exe» se lee «fotoexe.jpg».</summary>
    private static bool TurnsTextAround(char character) =>
        character is '\u061C' or '\u200E' or '\u200F' or (>= '\u202A' and <= '\u202E') or (>= '\u2066' and <= '\u2069');

    private static bool IsReserved(string stem) =>
        Reserved.Contains(stem)
        || (stem.Length == 4
            && (stem.StartsWith("COM", StringComparison.OrdinalIgnoreCase) || stem.StartsWith("LPT", StringComparison.OrdinalIgnoreCase))
            && stem[3] is (>= '0' and <= '9') or '¹' or '²' or '³');

    private static string Shorten(string name)
    {
        string extension = Path.GetExtension(name);
        if (Encoding.UTF8.GetByteCount(extension) > MaximumBytes / 2)
        {
            // Un punto seguido de media página no es una extensión.
            extension = "";
        }

        string stem = name[..^extension.Length];
        int left = MaximumBytes - Encoding.UTF8.GetByteCount(extension);
        var kept = new StringBuilder();
        foreach (Rune rune in stem.EnumerateRunes())
        {
            // Un emoji ocupa dos caracteres: no se deja la mitad.
            left -= rune.Utf8SequenceLength;
            if (left < 0)
            {
                break;
            }

            kept.Append(rune.ToString());
        }

        return kept.Append(extension).ToString().TrimEnd('.', ' ');
    }
}
