using System.Text;

namespace RemoteDevices.Simulation;

/// <summary>
/// Cuadro de texto del móvil simulado. Tiene los mismos límites que Android 13: solo escribe con teclas lo que
/// trae Virtual.kcm, más las letras que se arman con una de sus cinco tildes.
/// </summary>
public sealed class FakeTextField
{
    private const string DeadKeys = "\u0300\u0301\u0302\u0303\u0308";
    private readonly StringBuilder _text = new();

    public string Text => _text.ToString();

    /// <summary>Escribe un carácter como si fuera una tecla. Falso si Android no tiene forma de hacerlo.</summary>
    internal bool Type(char character)
    {
        string parts = character.ToString().Normalize(NormalizationForm.FormD);
        bool hasKey = character is 'ç' or 'Ç' or 'ß'
            || (char.IsAscii(parts[0]) && (parts.Length == 1 || (parts.Length == 2 && DeadKeys.Contains(parts[1], StringComparison.Ordinal))));
        if (hasKey)
        {
            _text.Append(character);
        }

        return hasKey;
    }

    internal void Paste(string text) => _text.Append(text);

    internal void Press(int key)
    {
        // Las letras solo llegan como tecla con Ctrl, y esas las atiende FakeInput.
        const int Enter = 66;
        const int Backspace = 67;
        if (key == Enter)
        {
            _text.Append('\n');
        }
        else if (key == Backspace && _text.Length > 0)
        {
            _text.Length--;
        }
    }
}
