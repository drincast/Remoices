using System.Text;

namespace RemoteDevices.Scrcpy.Control;

/// <summary>Un punto de la imagen que se está viendo. El móvil lo descarta si ya cambió de tamaño, por ejemplo al girar.</summary>
/// <param name="X">Píxel dentro de la imagen, desde la izquierda.</param>
/// <param name="Y">Píxel dentro de la imagen, desde arriba.</param>
/// <param name="Width">Ancho de esa imagen.</param>
/// <param name="Height">Alto de esa imagen.</param>
public readonly record struct ScreenPoint(int X, int Y, int Width, int Height);

public enum TouchAction
{
    Down = 0,
    Up = 1,
    Move = 2,
}

/// <summary>Maneja el móvil que se está viendo. Ninguna orden espera respuesta ni falla: si el móvil ya no está, se pierde.</summary>
public interface IPhoneControl
{
    /// <summary>Si un texto cabe en el portapapeles que acepta scrcpy: 256 KB, unas cien páginas.</summary>
    static bool CanPaste(string text) => Encoding.UTF8.GetByteCount(text) <= ControlMessage.MaxClipboard;

    /// <summary>Apoya, mueve o levanta un dedo.</summary>
    /// <param name="action">Lo que hace el dedo.</param>
    /// <param name="finger">Número del dedo, para distinguirlos si hay varios.</param>
    /// <param name="point">Dónde está.</param>
    void Touch(TouchAction action, int finger, ScreenPoint point);

    /// <summary>Gira la rueda del ratón sobre un punto. Uno es un paso de la rueda.</summary>
    /// <param name="point">Dónde está el puntero.</param>
    /// <param name="right">Pasos hacia la derecha; negativo hacia la izquierda.</param>
    /// <param name="up">Pasos hacia arriba; negativo hacia abajo.</param>
    void Scroll(ScreenPoint point, double right, double up);

    /// <summary>Pulsa y suelta una tecla o un botón.</summary>
    void Press(PhoneKey key, PhoneModifiers modifiers = PhoneModifiers.None);

    /// <summary>
    /// Escribe donde esté el cursor. Los caracteres sin tecla en Android, como ¿ o un emoji, se pegan, y eso
    /// cambia lo que hubiera en el portapapeles del móvil.
    /// </summary>
    void Type(string text);

    /// <summary>
    /// Copia un texto en el móvil y lo pega donde esté el cursor. Lo que se haga después espera a que el texto
    /// esté listo, para que no se adelante. Si resulta null, el móvil pega lo que ya tuviera copiado.
    /// </summary>
    void Paste(Task<string?> text);

    /// <summary>
    /// Pide un fotograma completo. Los demás solo traen los cambios, y una grabación no puede empezar por uno de esos.
    /// </summary>
    void Refresh();
}
