package remotedevices.pc

import remotedevices.link.messages.HeldKeys
import remotedevices.link.messages.KeyChange
import remotedevices.link.messages.Message
import remotedevices.link.messages.MessageType
import remotedevices.link.messages.PointerButtonChange
import remotedevices.link.messages.PointerMove
import remotedevices.link.messages.PointerPlace
import remotedevices.link.messages.PointerWheel
import remotedevices.link.messages.RemoteKey
import remotedevices.link.messages.TypedText
import java.util.concurrent.CopyOnWriteArrayList
import kotlin.math.roundToInt

/** Un [PcInput] que apunta con palabras cortas lo que mandaría. Los lugares van en partes de 100. */
internal class SentInput {
    private val done = CopyOnWriteArrayList<String>()

    val input = PcInput({ type, payload -> done += describe(Message(type, payload)) }, { "a" })

    /** Lo mandado desde la última vez. */
    fun take(): String = done.joinToString(" ").also { done.clear() }

    private fun describe(message: Message): String = when (message.type) {
        MessageType.POINTER_MOVE -> PointerMove.read(message).let { "${held(it.held)}move${at(it.place)}" }
        MessageType.POINTER_BUTTON ->
            PointerButtonChange.read(message).let { "${held(it.held)}${if (it.isDown) "+" else "-"}${it.button}${at(it.place)}" }
        MessageType.POINTER_WHEEL -> PointerWheel.read(message).let { "${held(it.held)}wheel[${it.right},${it.up}]${at(it.place)}" }
        MessageType.TEXT -> "«${TypedText.read(message).text}»"
        MessageType.KEY -> KeyChange.read(message).let {
            "${held(it.held)}${if (it.isDown) "+" else "-"}${if (it.key == RemoteKey.CHARACTER) it.character else it.key}"
        }
        MessageType.INPUT_RELEASE -> "release"
        else -> "?"
    }

    private fun held(held: Int) = listOf(HeldKeys.CONTROL to "Ctrl", HeldKeys.SHIFT to "Shift", HeldKeys.ALT to "Alt", HeldKeys.META to "Win")
        .filter { held and it.first != 0 }.joinToString("") { it.second + "·" }

    private fun at(place: PointerPlace) = "(${part(place.x)},${part(place.y)})"

    private fun part(place: Int) = (place * 100.0 / PointerPlace.MAXIMUM).roundToInt()
}
