using System.Globalization;
using System.Text;

namespace RemoteDevices.Link.Identity;

/// <summary>Nombres que llegan de otro PC. Se limpian porque se muestran en ventanas y en el historial.</summary>
public static class PeerName
{
    public const int MaximumBytes = 256;

    private const int MaximumLength = 48;

    private const string Unknown = "PC sin nombre";

    /// <summary>Nombre de este PC.</summary>
    public static string Mine => Clean(Environment.MachineName);

    public static string Clean(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var clean = new StringBuilder();
        foreach (Rune rune in name.EnumerateRunes())
        {
            // Quita saltos de línea y marcas invisibles, que podrían disfrazar un nombre de otro.
            UnicodeCategory category = Rune.GetUnicodeCategory(rune);
            if (category is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator
                or UnicodeCategory.ParagraphSeparator or UnicodeCategory.PrivateUse or UnicodeCategory.OtherNotAssigned
                || rune == Rune.ReplacementChar)
            {
                continue;
            }

            if (clean.Length + rune.Utf16SequenceLength > MaximumLength)
            {
                break;
            }

            clean.Append(rune.ToString());
        }

        string result = clean.ToString().Trim();
        return result.Length == 0 ? Unknown : result;
    }
}
