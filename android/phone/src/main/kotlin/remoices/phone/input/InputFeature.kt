package remoices.phone.input

import remoices.link.messages.InputState
import remoices.link.messages.KeyChange
import remoices.link.messages.Message
import remoices.link.messages.MessageType
import remoices.link.messages.PointerButton
import remoices.link.messages.PointerButtonChange
import remoices.link.messages.PointerMove
import remoices.link.messages.PointerPlace
import remoices.link.messages.PointerWheel
import remoices.link.messages.RemoteKey
import remoices.link.messages.TypedText
import remoices.link.transport.LinkClock
import remoices.link.transport.LinkSession
import remoices.phone.PhoneFeature

/**
 * Pasa a este móvil el ratón y el teclado del visor, si la persona lo permitió. El botón izquierdo es el dedo, el derecho es
 * Atrás, el del medio es Inicio y la rueda desliza. Nunca registra qué se toca ni qué se escribe.
 */
class InputFeature(
    private val session: LinkSession,
    private val hands: PhoneHands,
    clock: () -> Long = { LinkClock.ticks / LinkClock.TICKS_PER_MILLISECOND },
) : PhoneFeature {
    private val gate = Any()
    private val finger = Finger(hands, clock) { tell(InputState.REFUSED) }
    private var told = InputState.READY

    init {
        hands.onStateChanged = ::check
        check()
    }

    override fun handle(message: Message): Boolean {
        // Se lee entero aunque no se vaya a usar: un mensaje mal hecho cierra la conexión siempre.
        when (message.type) {
            MessageType.POINTER_MOVE -> PointerMove.read(message).let { act { finger.move(it.place.spot()) } }
            MessageType.POINTER_BUTTON -> PointerButtonChange.read(message).let { act { press(it) } }
            MessageType.POINTER_WHEEL -> PointerWheel.read(message).let { act { turn(it) } }
            MessageType.KEY -> KeyChange.read(message).let { act { press(it) } }
            MessageType.TEXT -> TypedText.read(message).let { act { report(hands.type(it.text)) } }
            MessageType.INPUT_RELEASE -> {
                message.parseEmpty()
                finger.lift()
            }
            else -> return false
        }
        return true
    }

    override fun close() {
        hands.onStateChanged = {}
        finger.lift()
    }

    private inline fun act(action: () -> Unit) {
        if (hands.state == InputState.READY) action()
    }

    private fun press(change: PointerButtonChange) {
        val spot = change.place.spot()
        when (change.button) {
            PointerButton.LEFT -> {
                if (change.isDown) {
                    tell(InputState.READY)
                    finger.down(spot)
                } else {
                    finger.up(spot)
                }
            }
            PointerButton.RIGHT, PointerButton.BACK -> if (change.isDown) report(hands.press(PhoneButton.BACK))
            PointerButton.MIDDLE -> if (change.isDown) report(hands.press(PhoneButton.HOME))
            PointerButton.FORWARD -> Unit
        }
    }

    private fun turn(wheel: PointerWheel) =
        finger.turn(wheel.place.spot(), right = wheel.right * PER_STEP / PointerWheel.STEP, down = -wheel.up * PER_STEP / PointerWheel.STEP)

    /** Una tecla se pulsa y se suelta de una vez. Si el visor la mantiene, la repite él. */
    private fun press(change: KeyChange) {
        if (!change.isDown) return
        when (change.key) {
            RemoteKey.ESCAPE, RemoteKey.PHONE_BACK -> report(hands.press(PhoneButton.BACK))
            RemoteKey.PHONE_HOME -> report(hands.press(PhoneButton.HOME))
            RemoteKey.PHONE_RECENTS -> report(hands.press(PhoneButton.RECENTS))
            RemoteKey.CHARACTER -> report(hands.press(change.character, change.held))
            in HOLDING -> Unit // Cada tecla ya dice cuáles se mantienen.
            else -> report(hands.press(change.key, change.held))
        }
    }

    private fun report(isAccepted: Boolean) = tell(if (isAccepted) InputState.READY else InputState.REFUSED)

    /** La persona lo permitió o lo quitó. */
    private fun check() {
        val now = hands.state
        if (now != InputState.READY) finger.lift()
        tell(now)
    }

    private fun tell(state: InputState) = synchronized(gate) {
        if (told != state) {
            told = state
            session.post(MessageType.INPUT_STATE, state.write())
        }
    }

    private fun PointerPlace.spot() = Spot(x, y)

    private companion object {
        /** Lo que avanza un paso de la rueda: un octavo de la pantalla. */
        const val PER_STEP = PointerPlace.MAXIMUM / 8

        val HOLDING = setOf(
            RemoteKey.SHIFT_LEFT,
            RemoteKey.SHIFT_RIGHT,
            RemoteKey.CONTROL_LEFT,
            RemoteKey.CONTROL_RIGHT,
            RemoteKey.ALT_LEFT,
            RemoteKey.META_LEFT,
        )
    }
}
