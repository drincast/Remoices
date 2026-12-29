package remotedevices.pc

import remotedevices.link.LinkException
import remotedevices.link.LinkProblem
import remotedevices.link.messages.Message
import remotedevices.link.messages.MessageType
import remotedevices.link.messages.PayloadWriter
import remotedevices.link.transport.LinkClock
import remotedevices.link.transport.LinkSession
import java.io.Closeable

/** Conexión abierta con un PC, vista desde la app. */
class PcConnection internal constructor(private val link: LinkSession, val name: String) : Closeable {
    val screen = PcScreen(link)

    val input = PcInput(link::post, { screen.current })

    /** Tiempo de ida y vuelta de la red en milisegundos, o nada hasta la primera medida. */
    val roundTrip: Int? get() = link.roundTrip.takeIf { it >= 0 }?.let { (it / LinkClock.TICKS_PER_MILLISECOND).toInt() }

    /** Avisa una sola vez, con el motivo, cuando cualquiera de los dos lados corta. */
    fun onEnded(listener: (LinkException) -> Unit) = link.onEnded(listener)

    /** Empieza a recibir. Antes hay que apuntarse a los avisos que interesen, para no perder los primeros. */
    fun start() = link.start(::receive)

    override fun close() {
        input.close()
        link.close()
    }

    private fun receive(message: Message) {
        if (!screen.handle(message) && !input.handle(message) && !handleUnused(message)) {
            throw LinkException(LinkProblem.PROTOCOL, "Mensaje desconocido: ${message.type}.")
        }
    }

    /** La app no recibe archivos ni comparte el portapapeles: rechaza lo primero, para que el PC no se quede esperando. */
    private fun handleUnused(message: Message): Boolean = when (message.type) {
        MessageType.FILE_OFFER -> {
            val file = message.read().i32()
            link.post(MessageType.FILE_REFUSE, PayloadWriter().i32(file).byte(DECLINED).written)
            true
        }
        MessageType.CLIPBOARD_TEXT, MessageType.CLIPBOARD_STATE, MessageType.FILE_CANCEL -> true
        else -> false
    }

    private companion object {
        const val DECLINED = 1
    }
}
