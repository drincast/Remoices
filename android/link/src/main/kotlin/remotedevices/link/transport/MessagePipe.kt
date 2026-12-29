package remotedevices.link.transport

import remotedevices.link.LinkException
import remotedevices.link.LinkProblem
import remotedevices.link.identity.PeerId
import remotedevices.link.messages.Message
import remotedevices.link.messages.MessageType
import remotedevices.link.messages.PayloadReader
import remotedevices.link.messages.Refused
import remotedevices.link.messages.Slice
import java.io.Closeable
import java.io.DataInputStream
import java.io.IOException

/**
 * Parte la conexión en mensajes: un byte de tipo, cuatro de longitud y el contenido. Bloquea el hilo que lo usa; admite un
 * hilo leyendo y otro escribiendo a la vez.
 */
class MessagePipe(internal val channel: SecureChannel) : Closeable {
    private val input = DataInputStream(channel.input)
    private val readHeader = ByteArray(HEADER_LENGTH)

    /** Tamaño máximo que se acepta al leer. */
    var limit = GREETING_LIMIT

    val peer: PeerId get() = channel.peer

    fun read(): Message = guard {
        input.readFully(readHeader)
        var length = 0L
        for (index in 1 until HEADER_LENGTH) length = length or ((readHeader[index].toLong() and 0xFF) shl (8 * (index - 1)))
        if (length > limit) throw PayloadReader.malformed()
        val payload = ByteArray(length.toInt())
        input.readFully(payload)
        Message(readHeader[0].toInt() and 0xFF, payload)
    }

    /** Lee un mensaje que debe ser de un tipo dado. Un rechazo se convierte en su error. */
    fun expect(type: Int): Message {
        val message = read()
        if (message.type == MessageType.REFUSED) {
            val problem = Refused.read(message).problem
            throw LinkException(problem, "El otro equipo no dejó entrar: $problem.")
        }
        return if (message.type == type) message else throw PayloadReader.malformed()
    }

    fun write(type: Int, payload: ByteArray = NOTHING, more: Slice = Slice.EMPTY) = guard {
        val length = payload.size + more.length
        // Lo corto viaja en un solo registro cifrado; lo largo no se copia.
        val together = if (length <= ONE_RECORD) length else payload.size
        val start = ByteArray(HEADER_LENGTH + together)
        start[0] = type.toByte()
        for (index in 1 until HEADER_LENGTH) start[index] = (length shr (8 * (index - 1))).toByte()
        payload.copyInto(start, HEADER_LENGTH)
        if (length <= ONE_RECORD) {
            more.array.copyInto(start, HEADER_LENGTH + payload.size, more.offset, more.offset + more.length)
        }
        channel.output.write(start)
        if (length > ONE_RECORD) channel.output.write(more.array, more.offset, more.length)
        channel.output.flush()
    }

    override fun close() = channel.close()

    /** Un registro alterado o repetido también llega aquí: TLS lo detecta y da la conexión por rota. */
    private inline fun <T> guard(action: () -> T): T = try {
        action()
    } catch (error: IOException) {
        throw closed(error)
    } catch (error: IllegalStateException) {
        throw closed(error)
    }

    companion object {
        /** Mientras no se sabe quién es, nadie puede pedir que se reserve más memoria que esta. */
        const val GREETING_LIMIT = 4096

        /** Con la conexión abierta. Cabe un fotograma clave de una pantalla 4K. */
        const val SESSION_LIMIT = 16 * 1024 * 1024

        private const val HEADER_LENGTH = 5

        private const val ONE_RECORD = 1024

        private val NOTHING = ByteArray(0)

        private fun closed(cause: Exception) = LinkException(LinkProblem.CLOSED, "Se cortó la conexión con el otro equipo.", cause)
    }
}
