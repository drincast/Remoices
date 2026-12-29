using System.Text;
using Remoices.Agent.Linux.Native;

namespace Remoices.Agent.Linux.Input;

/// <summary>Una tecla y lo que hay que mantener para que escriba algo.</summary>
internal readonly record struct X11Key(byte Code, bool NeedsShift, bool NeedsLevel3);

/// <summary>
/// Busca con qué tecla se escribe cada signo en el teclado que tenga puesto la persona. Lo que ese teclado no tiene se pone un
/// rato en una tecla que no exista, y se quita al terminar.
/// </summary>
internal sealed unsafe class X11Keyboard : IDisposable
{
    private const int MostSpares = 12;

    // Un programa busca la letra cuando atiende la tecla, no cuando se pulsa. Cambiar el teclado antes le daría otra, o ninguna.
    private static readonly TimeSpan SettleTime = TimeSpan.FromMilliseconds(150);

    private readonly XConnection _x;
    private readonly Dictionary<(Rune Character, byte Group, byte Locked), X11Key?> _known = [];
    private readonly List<Spare> _spares = [];
    private bool _hasSpares;
    private long _pressed = -(long)SettleTime.TotalMilliseconds;

    public X11Keyboard(XConnection x) => _x = x;

    /// <summary>La tecla de ese nombre, o null si el teclado no la tiene.</summary>
    public byte? Find(uint keysym) => X11.KeysymToKeycode(_x.Display, keysym) is var code && code != 0 ? code : null;

    /// <summary>La tecla que lleva ese signo, para una combinación. Aquí importa la tecla, no cómo se escribe el signo.</summary>
    public byte? FindForShortcut(char character)
    {
        Refresh();
        var wanted = new Rune(character);
        X11.GetKeyboardState(_x.Display, X11.CoreKeyboard, out X11.KeyboardState state);

        // Si el idioma activo no tiene la letra (ruso, griego), vale la de otro de los que haya puestos.
        foreach (byte group in (ReadOnlySpan<byte>)[state.Group, 0, 1, 2, 3])
        {
            if (Search(wanted, group, locked: 0) is { } found)
            {
                return found.Code;
            }
        }

        return null;
    }

    /// <summary>
    /// Con qué teclas se escribe un texto, por tandas. Lo que no se pueda escribir se salta. Una tanda llega con todas sus teclas
    /// prestadas ya puestas: un programa que apenas empieza a leer el teclado no se entera de lo que cambie mientras lo lee, y esa
    /// letra le llegaría vacía. Hay que pulsar cada tanda, y avisar con <see cref="Pressed"/>, antes de pedir la siguiente.
    /// </summary>
    public IEnumerable<IReadOnlyList<X11Key>> FindForText(string text)
    {
        var batch = new List<X11Key>();
        var borrowed = new HashSet<byte>();
        foreach (Rune character in text.EnumerateRunes())
        {
            if (batch.Count == 0)
            {
                Refresh();
            }

            if (FindOwn(character) is { } own)
            {
                batch.Add(own);
                continue;
            }

            if (FindSpare(character, borrowed) is not { } spare)
            {
                if (borrowed.Count == 0)
                {
                    continue;
                }

                // No caben más signos distintos: primero hay que pulsar los que ya están.
                yield return batch;
                batch = [];
                borrowed.Clear();
                Refresh();
                spare = FindSpare(character, borrowed)!;
            }

            Lend(spare, character);
            borrowed.Add(spare.Code);
            batch.Add(new X11Key(spare.Code, false, false));
        }

        if (batch.Count > 0)
        {
            yield return batch;
        }
    }

    /// <summary>Se acaba de pulsar una tecla, sea cual sea.</summary>
    public void Pressed() => _pressed = Environment.TickCount64;

    public void Dispose()
    {
        foreach (Spare spare in _spares.Where(spare => spare.Character is not null))
        {
            Assign(spare.Code, 0);
        }
    }

    /// <summary>Si la persona cambió de teclado, lo que se sabía ya no vale.</summary>
    private void Refresh()
    {
        while (X11.Pending(_x.Display) > 0)
        {
            X11.Event found;
            X11.NextEvent(_x.Display, &found);
            if (found.Type == X11.MappingNotify)
            {
                X11.RefreshKeyboardMapping(&found);
                _known.Clear();
            }
        }
    }

    /// <summary>La tecla que ya lo escribe en el teclado que hay puesto, o null.</summary>
    private X11Key? FindOwn(Rune character)
    {
        X11.GetKeyboardState(_x.Display, X11.CoreKeyboard, out X11.KeyboardState state);
        var place = (character, state.Group, state.Locked);
        if (!_known.TryGetValue(place, out X11Key? found))
        {
            found = Search(character, state.Group, state.Locked);
            _known[place] = found;
        }

        return found;
    }

    private X11Key? Search(Rune character, byte group, byte locked)
    {
        X11.DisplayKeycodes(_x.Display, out int first, out int last);
        uint level3 = X11.KeysymToModifiers(_x.Display, Keysyms.Level3);
        foreach ((bool shift, bool third) in ((bool, bool)[])[(false, false), (true, false), (false, true), (true, true)])
        {
            if (third && level3 == 0)
            {
                break;
            }

            uint state = ((uint)group << X11.GroupShift) | locked | (shift ? X11.ShiftMask : 0) | (third ? level3 : 0);
            for (int code = first; code <= last; code++)
            {
                if (X11.LookupKeysym(_x.Display, (byte)code, state, out _, out nuint keysym) != 0
                    && Keysyms.ToUnicode(keysym) == (uint)character.Value
                    && !_spares.Exists(spare => spare.Code == code))
                {
                    return new X11Key((byte)code, shift, third);
                }
            }
        }

        return null;
    }

    /// <summary>La que ya tenga ese signo o, si ninguna lo tiene, la usada hace más tiempo. Null si no queda ninguna libre.</summary>
    private Spare? FindSpare(Rune character, HashSet<byte> taken)
    {
        if (!_hasSpares)
        {
            FindSpares();
        }

        return _spares.Find(spare => spare.Character == character) ?? _spares.Find(spare => !taken.Contains(spare.Code));
    }

    /// <summary>Pone el signo en esa tecla, que no existe en el teclado de verdad.</summary>
    private void Lend(Spare spare, Rune character)
    {
        if (!Has(spare.Code, character))
        {
            Assign(spare.Code, Keysyms.Of(character));
        }

        // La usada hace más tiempo queda siempre la primera.
        _spares.Remove(spare);
        _spares.Add(new Spare(spare.Code, character));
    }

    /// <summary>Si la persona cambió de teclado, lo prestado se borró sin avisar.</summary>
    private bool Has(byte code, Rune character) => X11.KeycodeToKeysym(_x.Display, code, 0, 0) == Keysyms.Of(character);

    private void FindSpares()
    {
        _hasSpares = true;
        X11.DisplayKeycodes(_x.Display, out int first, out int last);
        for (int code = last; code >= first && _spares.Count < MostSpares; code--)
        {
            bool empty = true;
            for (int place = 0; place < 16 && empty; place++)
            {
                empty = X11.KeycodeToKeysym(_x.Display, (byte)code, place / 4, place % 4) == 0;
            }

            if (empty)
            {
                _spares.Add(new Spare((byte)code, null));
            }
        }
    }

    private void Assign(byte code, uint keysym)
    {
        TimeSpan early = SettleTime - TimeSpan.FromMilliseconds(Environment.TickCount64 - _pressed);
        if (early > TimeSpan.Zero)
        {
            Thread.Sleep(early);
        }

        // Lo mismo con y sin mayúsculas, para que Bloq Mayús no lo cambie.
        nuint* keysyms = stackalloc nuint[2] { keysym, keysym };
        X11.ChangeKeyboardMapping(_x.Display, code, 2, keysyms, 1);
        X11.Sync(_x.Display, 0);
    }

    private sealed record Spare(byte Code, Rune? Character);
}
