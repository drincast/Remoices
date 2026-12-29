using System.Text;
using RemoteDevices.Agent.Linux.Native;
using RemoteDevices.Agent.Linux.Ui;

namespace RemoteDevices.Agent.Linux.Input;

/// <summary>Una tecla que tiene un signo.</summary>
/// <param name="Code">Número de Linux.</param>
/// <param name="Group">En cuál de los idiomas puestos.</param>
/// <param name="Level">0 sola, 1 con Mayús, 2 con AltGr y 3 con las dos.</param>
internal readonly record struct KeyPlace(int Code, int Group, int Level);

/// <summary>Una pulsación.</summary>
/// <param name="Keysym">Qué signo buscar en el teclado puesto.</param>
/// <param name="Exact">O qué tecla pulsar, cuando buscarlo daría otra cosa.</param>
internal readonly record struct WaylandKey(uint Keysym, KeyPlace? Exact = null);

/// <summary>
/// Con qué teclas se escribe un signo en un escritorio Wayland. El portal solo pulsa teclas que el teclado puesto tenga, y una
/// letra con tilde casi nunca tiene la suya: se escribe con la tecla del acento y después la letra, como a mano.
/// </summary>
/// <param name="find">Dice en qué teclas está un signo, de la primera a la última.</param>
internal sealed class WaylandKeyboard(Func<uint, IReadOnlyList<KeyPlace>> find)
{
    // A mano, porque el agente va sin las tablas de idiomas de .NET para que pese menos.
    private static readonly (uint Accent, string Whole, string Letters)[] Accents =
    [
        (0xFE50, "àèìòùÀÈÌÒÙ", "aeiouAEIOU"),
        (0xFE51, "áéíóúýćńśźÁÉÍÓÚÝĆŃŚŹ", "aeiouycnszAEIOUYCNSZ"),
        (0xFE52, "âêîôûÂÊÎÔÛ", "aeiouAEIOU"),
        (0xFE53, "ãñõÃÑÕ", "anoANO"),
        (0xFE57, "äëïöüÿÄËÏÖÜ", "aeiouyAEIOU"),
        (0xFE58, "åÅ", "aA"),
        (0xFE59, "őűŐŰ", "ouOU"),
        (0xFE5A, "čďěňřšťžČĎĚŇŘŠŤŽ", "cdenrstzCDENRSTZ"),
        (0xFE5B, "çşÇŞ", "csCS"),
        (0xFE5C, "ąęĄĘ", "aeAE"),
    ];

    private static readonly Dictionary<int, (uint Accent, char Letter)> Parts = Accents
        .SelectMany(accent => accent.Whole.Select((whole, index) => (whole, accent.Accent, Letter: accent.Letters[index])))
        .ToDictionary(part => (int)part.whole, part => (part.Accent, part.Letter));

    /// <summary>Las pulsaciones, en orden. Vacío si este teclado no puede escribirlo.</summary>
    public IReadOnlyList<WaylandKey> Find(Rune character)
    {
        if (Find(Keysyms.Of(character)) is { } whole)
        {
            return [whole];
        }

        return Parts.TryGetValue(character.Value, out (uint Accent, char Letter) parts)
            && Find(parts.Accent) is { } accent
            && Find(Keysyms.Of(new Rune(parts.Letter))) is { } letter
                ? [accent, letter]
                : [];
    }

    private WaylandKey? Find(uint keysym)
    {
        IReadOnlyList<KeyPlace> places = find(keysym);
        if (places.Count == 0)
        {
            return null;
        }

        // GNOME se queda con la primera tecla que lo tenga, y si pide Mayús y AltGr a la vez la pulsa sin ellas y sale otro signo.
        KeyPlace first = places[0];
        return new WaylandKey(keysym, first.Level < 3 ? null : places.Where(place => place.Group == first.Group).MinBy(place => place.Level));
    }
}

/// <summary>Mira las teclas del teclado puesto. Lo sabe GTK, y solo se le puede preguntar en su hilo.</summary>
internal static unsafe class GtkKeyboard
{
    // Las teclas de X11 empiezan a contar ocho más arriba que las de Linux.
    private const int FirstCode = 8;

    private static readonly TimeSpan Limit = TimeSpan.FromMilliseconds(500);

    public static IReadOnlyList<KeyPlace> Find(uint keysym)
    {
        var answer = new TaskCompletionSource<KeyPlace[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        GtkThread.Post(() =>
        {
            Gdk.KeymapKey* keys = null;
            Gdk.KeymapGetEntries(Gdk.KeymapGet(Gdk.DisplayGetDefault()), keysym, &keys, out int count);
            var places = new KeyPlace[keys is null ? 0 : count];
            for (int index = 0; index < places.Length; index++)
            {
                places[index] = new KeyPlace((int)keys[index].Code - FirstCode, keys[index].Group, keys[index].Level);
            }

            Gtk.Free((nint)keys);
            answer.TrySetResult(places);
        });
        return answer.Task.Wait(Limit) ? answer.Task.Result : [];
    }
}
