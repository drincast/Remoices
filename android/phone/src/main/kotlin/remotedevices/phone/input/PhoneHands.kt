package remotedevices.phone.input

import remotedevices.link.messages.HeldKeys
import remotedevices.link.messages.InputState
import remotedevices.link.messages.PointerPlace
import remotedevices.link.messages.RemoteKey

/** Un punto de la pantalla, en partes de [PointerPlace.MAXIMUM] como en los mensajes. */
data class Spot(val x: Int, val y: Int)

/**
 * Un trozo de lo que hace un dedo en la pantalla.
 *
 * @property spots Por dónde pasa. Con uno solo, el dedo está quieto. Si continúa otro trozo, empieza donde aquel terminó.
 * @property delay Lo que espera antes de empezar, en milisegundos.
 * @property duration Lo que tarda en recorrerlo, en milisegundos.
 * @property isFirst El dedo toca la pantalla al empezar.
 * @property isLast El dedo se levanta al terminar.
 */
data class Stroke(val spots: List<Spot>, val delay: Long, val duration: Long, val isFirst: Boolean, val isLast: Boolean)

/** Dibuja en la pantalla lo que hace el dedo. */
fun interface TouchScreen {
    /**
     * @param done Avisa cuando termina ese trozo, y dice si llegó al final. Falso si la persona tocó la pantalla a la vez.
     * Nunca se llama antes de que esta función devuelva.
     * @return Falso si el sistema no lo aceptó. Entonces no avisa.
     */
    fun draw(stroke: Stroke, done: (Boolean) -> Unit): Boolean
}

enum class PhoneButton { BACK, HOME, RECENTS }

/** Lo que el sistema deja hacer en este móvil en nombre de quien lo maneja. Solo existe si la persona lo permitió. */
interface PhoneHands : TouchScreen {
    /** [InputState.READY], o [InputState.VIEW_ONLY] mientras la persona no lo permita. */
    val state: InputState

    /** Llamar cuando [state] cambie, desde cualquier hilo. */
    var onStateChanged: () -> Unit

    /** @return Falso si el sistema no lo aceptó. Igual en las demás. */
    fun press(button: PhoneButton): Boolean

    /** Pulsa y suelta. @param held Marcas de [HeldKeys]. */
    fun press(key: RemoteKey, held: Int): Boolean

    fun press(character: Char, held: Int): Boolean

    fun type(text: String): Boolean
}
