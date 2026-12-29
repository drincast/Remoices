package remotedevices.pc

import remotedevices.link.messages.HeldKeys
import remotedevices.link.messages.InputState
import remotedevices.link.messages.KeyChange
import remotedevices.link.messages.Message
import remotedevices.link.messages.MessageType
import remotedevices.link.messages.PointerButton
import remotedevices.link.messages.PointerButtonChange
import remotedevices.link.messages.PointerMove
import remotedevices.link.messages.PointerPlace
import remotedevices.link.messages.PointerWheel
import remotedevices.link.messages.RemoteKey
import remotedevices.link.messages.TypedText
import java.io.Closeable
import java.util.concurrent.Executors
import java.util.concurrent.RejectedExecutionException
import java.util.concurrent.TimeUnit
import kotlin.math.roundToInt

/**
 * El ratón y el teclado del PC, sobre la pantalla que se esté viendo. Los lugares van de 0, el borde izquierdo o el de
 * arriba, a 1. Nunca registra qué se pulsa ni qué se escribe.
 *
 * @param post Pone un mensaje en la fila de salida.
 * @param screen Pantalla que se está viendo.
 */
class PcInput internal constructor(private val post: (Int, ByteArray) -> Unit, private val screen: () -> String) : Closeable {
    private val later = Executors.newSingleThreadScheduledExecutor { work ->
        Thread(work, "Late pointer").apply { isDaemon = true }
    }
    private var waiting: PointerMove? = null
    private var movedAt = 0L

    /** El PC deja o no deja que lo manejen. Llega en el hilo que lee la red. */
    @Volatile
    var onState: (InputState) -> Unit = {}

    /** @param held Teclas que se mantienen, de [HeldKeys]. */
    @Synchronized
    fun move(x: Double, y: Double, held: Int = HeldKeys.NONE) {
        val move = PointerMove(place(x, y), held)
        val early = movedAt + MOVE_EVERY - System.nanoTime()
        if (movedAt == 0L || early <= 0) {
            waiting = null
            send(move)
            return
        }
        if (waiting == null) sendLater(early)
        waiting = move // solo importa el último
    }

    fun press(button: PointerButton, isDown: Boolean, x: Double, y: Double, held: Int = HeldKeys.NONE) =
        sendAt(MessageType.POINTER_BUTTON, PointerButtonChange(place(x, y), button, isDown, held).write())

    /** Gira la rueda. [right] y [up] van en pasos de una rueda normal, y pueden ser partes de uno. */
    fun turn(right: Double, up: Double, x: Double, y: Double, held: Int = HeldKeys.NONE) =
        sendAt(MessageType.POINTER_WHEEL, PointerWheel(place(x, y), steps(right), steps(up), held).write())

    fun press(key: RemoteKey, isDown: Boolean, held: Int = HeldKeys.NONE) =
        send(MessageType.KEY, KeyChange(key, NOTHING, isDown, held).write())

    fun press(character: Char, isDown: Boolean, held: Int = HeldKeys.NONE) =
        send(MessageType.KEY, KeyChange(RemoteKey.CHARACTER, character, isDown, held).write())

    /** Pulsa y suelta una tecla, y suelta también las que se mantenían. */
    fun tap(key: RemoteKey, held: Int = HeldKeys.NONE) {
        press(key, true, held)
        press(key, false, held)
        if (held != HeldKeys.NONE) release()
    }

    /** Igual, con la tecla de un signo: así van las órdenes como Ctrl+C. */
    fun tap(character: Char, held: Int) {
        press(character, true, held)
        press(character, false, held)
        release()
    }

    /** Escribe texto ya hecho, con sus acentos. Lo que no se escribe, como un salto de línea, se quita. */
    fun type(text: String) {
        val clean = text.filterNot(Char::isISOControl)
        var start = 0
        while (start < clean.length) {
            // Cada signo ocupa como mucho 4 bytes, y uno de los que van en dos partes no se puede cortar.
            var end = minOf(start + TypedText.MAXIMUM_BYTES / 4, clean.length)
            if (end < clean.length && clean[end - 1].isHighSurrogate()) end--
            send(MessageType.TEXT, TypedText(clean.substring(start, end)).write())
            start = end
        }
    }

    /** Suelta todo lo que siga pulsado allí. */
    fun release() = send(MessageType.INPUT_RELEASE, ByteArray(0))

    override fun close() {
        later.shutdownNow()
    }

    internal fun handle(message: Message): Boolean {
        if (message.type != MessageType.INPUT_STATE) return false
        onState(InputState.read(message))
        return true
    }

    private fun steps(turned: Double) =
        (turned * PointerWheel.STEP).coerceIn(-PointerWheel.MAXIMUM.toDouble(), PointerWheel.MAXIMUM.toDouble()).roundToInt()

    private fun place(x: Double, y: Double) = PointerPlace(screen(), part(x), part(y))

    private fun part(place: Double) = (place.coerceIn(0.0, 1.0) * PointerPlace.MAXIMUM).roundToInt()

    private fun sendLater(nanoseconds: Long) = try {
        later.schedule(::sendWaiting, nanoseconds, TimeUnit.NANOSECONDS)
        Unit
    } catch (_: RejectedExecutionException) {
        // Ya se cerró: nadie espera ese movimiento.
    }

    @Synchronized
    private fun sendWaiting() {
        waiting?.let(::send)
        waiting = null
    }

    private fun send(move: PointerMove) {
        movedAt = System.nanoTime()
        post(MessageType.POINTER_MOVE, move.write())
    }

    /** Lo que se pulsa ya dice dónde. Un movimiento atrasado llegaría después y sacaría el puntero de su sitio. */
    @Synchronized
    private fun sendAt(type: Int, payload: ByteArray) {
        waiting = null
        post(type, payload)
    }

    /** Una tecla puede actuar donde esté el puntero, así que antes va el movimiento que falte. */
    @Synchronized
    private fun send(type: Int, payload: ByteArray) {
        sendWaiting()
        post(type, payload)
    }

    private companion object {
        /** Un dedo avisa muchas veces por segundo. El PC no necesita más de estas. En nanosegundos. */
        const val MOVE_EVERY = 8_000_000L

        const val NOTHING = '\u0000'
    }
}
