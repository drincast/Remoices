using System.Collections.Frozen;
using System.Text;

namespace RemoteDevices.Scrcpy.Control;

/// <summary>
/// Decide cómo escribir un texto en el móvil. Android solo sabe convertir en teclas los caracteres de su
/// teclado virtual (Virtual.kcm) y las letras que scrcpy arma con una tilde y una letra (KeyComposition). Lo
/// demás, como ¿ ¡ € o un emoji, no tiene tecla y hay que pegarlo.
/// </summary>
internal static class TypedText
{
    /// <summary>Lo más largo que scrcpy acepta como teclas, en bytes.</summary>
    private const int MaxTypedBytes = 300;

    private static readonly FrozenSet<char> Letters = (
        "ÇçßÀÈÌÒÙàèìòùǸǹẀẁỲỳ"
        + "ÁÉÍÓÚÝáéíóúýĆćĹĺŃńŔŕŚśŹźǴǵḈḉḰḱḾḿṔṕẂẃ"
        + "ÂÊÎÔÛâêîôûĈĉĜĝĤĥĴĵŜŝŴŵŶŷẐẑ"
        + "ÃÑÕãñõĨĩŨũẼẽỸỹ"
        + "ÄËÏÖÜäëïöüÿŸḦḧẄẅẌẍẗ").ToFrozenSet();

    /// <summary>Junta cada letra con su tilde y quita lo que no se escribe, como un Enter suelto.</summary>
    public static string Clean(string text) =>
        string.Concat(text.Where(c => !char.IsControl(c))).Normalize(NormalizationForm.FormC);

    /// <summary>Si todo el texto se puede escribir con teclas. Así no se toca el portapapeles del móvil.</summary>
    public static bool HasKeys(string text) =>
        text.All(c => c is >= ' ' and <= '~' || Letters.Contains(c)) && Encoding.UTF8.GetByteCount(text) <= MaxTypedBytes;
}
