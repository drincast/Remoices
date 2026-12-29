using System.Text;
using RemoteDevices.Agent.Linux.Native;

namespace RemoteDevices.Agent.Linux.Input;

/// <summary>Una tecla y lo que hay que mantener para que escriba algo.</summary>
internal readonly record struct X11Key(byte Code, bool NeedsShift, bool NeedsLevel3);

/// <summary>
/// Busca con qué tecla se escribe cada signo en el teclado que tenga puesto la persona. Lo que ese teclado no tiene se pone un
/// rato en una tecla que no exista, y se quita al terminar.
/// </summary>
internal sealed unsafe class X11Keyboard : IDisposable
{
    private const int MostSpares = 12;

    // Los programas leen el teclado nuevo cuando les llega el aviso. Cambiar otra vez la tecla antes daría otra letra.
    private static readonly TimeSpan ReuseAfter = TimeSpan.FromMilliseconds(150);

    private readonly XConnection _x;
    private readonly Dictionary<(Rune Character, byte Group, byte Locked), X11Key?> _known = [];
    private readonly List<Spare> _spares = [];
    private bool _hasSpares;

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

    /// <summary>Cómo escribir un signo ahora mismo. Null si no se puede.</summary>
    public X11Key? FindForText(Rune character)
    {
        Refresh();
        X11.GetKeyboardState(_x.Display, X11.CoreKeyboard, out X11.KeyboardState state);
        var place = (character, state.Group, state.Locked);
        if (!_known.TryGetValue(place, out X11Key? found))
        {
            found = Search(character, state.Group, state.Locked);
            _known[place] = found;
        }

        return found ?? Borrow(character);
    }

    public void Dispose()
    {
        foreach (Spare spare in _spares.Where(spare => spare.Character is not null))
        {
            Assign(spare.Code, 0);
        }

        X11.Sync(_x.Display, 0);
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

    /// <summary>Pone el signo en una tecla que no existe en el teclado de verdad.</summary>
    private X11Key? Borrow(Rune character)
    {
        if (!_hasSpares)
        {
            FindSpares();
        }

        if (_spares.Count == 0)
        {
            return null;
        }

        int index = _spares.FindIndex(spare => spare.Character == character);
        Spare spare = _spares[index < 0 ? 0 : index];
        if (index < 0)
        {
            TimeSpan early = ReuseAfter - TimeSpan.FromMilliseconds(Environment.TickCount64 - spare.UsedAt);
            if (spare.Character is not null && early > TimeSpan.Zero)
            {
                Thread.Sleep(early);
            }

            Assign(spare.Code, Keysyms.Of(character));
            X11.Sync(_x.Display, 0);
        }

        // La usada hace más tiempo queda siempre la primera.
        _spares.Remove(spare);
        _spares.Add(new Spare(spare.Code, character, Environment.TickCount64));
        return new X11Key(spare.Code, false, false);
    }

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
                _spares.Add(new Spare((byte)code, null, 0));
            }
        }
    }

    private void Assign(byte code, uint keysym)
    {
        // Lo mismo con y sin mayúsculas, para que Bloq Mayús no lo cambie.
        nuint* keysyms = stackalloc nuint[2] { keysym, keysym };
        X11.ChangeKeyboardMapping(_x.Display, code, 2, keysyms, 1);
    }

    private sealed record Spare(byte Code, Rune? Character, long UsedAt);
}
