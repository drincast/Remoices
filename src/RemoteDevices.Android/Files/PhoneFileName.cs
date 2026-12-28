using System.Text;

namespace RemoteDevices.Android.Files;

/// <summary>Nombres válidos en el almacenamiento compartido de Android.</summary>
internal static class PhoneFileName
{
    private const int MaxBytes = 200; // Android admite 255; queda sitio para " (12)".
    private const string Forbidden = "\"*/:<>?\\|";

    public static string Clean(string name)
    {
        string clean = string.Concat(name.Select(c => char.IsControl(c) || Forbidden.Contains(c, StringComparison.Ordinal) ? '_' : c)).Trim();
        if (clean.Trim('.').Length == 0)
        {
            return "archivo";
        }

        string extension = Path.GetExtension(clean);
        var stem = new StringBuilder(Path.GetFileNameWithoutExtension(clean));
        while (stem.Length > 1 && Encoding.UTF8.GetByteCount(stem.ToString() + extension) > MaxBytes)
        {
            // Un emoji ocupa dos caracteres: no se deja la mitad.
            stem.Length -= char.IsLowSurrogate(stem[^1]) ? 2 : 1;
        }

        return stem.ToString() + extension;
    }

    /// <summary>"foto.jpg", "foto (1).jpg", "foto (2).jpg"…</summary>
    public static string Numbered(string name, int number) =>
        number == 0 ? name : $"{Path.GetFileNameWithoutExtension(name)} ({number}){Path.GetExtension(name)}";
}
