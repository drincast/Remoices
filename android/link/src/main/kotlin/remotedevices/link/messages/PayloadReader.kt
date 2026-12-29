package remotedevices.link.messages

import remotedevices.link.LinkException
import remotedevices.link.LinkProblem
import java.nio.ByteBuffer
import java.nio.ByteOrder
import java.nio.charset.CharacterCodingException
import java.nio.charset.CodingErrorAction

/**
 * Lee los campos de un mensaje que viene de fuera. Cada lectura comprueba que haya datos, y un mensaje al que le falte o
 * le sobre algo se rechaza entero.
 */
class PayloadReader(private val payload: ByteArray) {
    private val fields = ByteBuffer.wrap(payload).order(ByteOrder.LITTLE_ENDIAN)

    fun byte(): Int = need(1).get().toInt() and 0xFF

    fun flag(): Boolean = when (byte()) {
        0 -> false
        1 -> true
        else -> throw malformed()
    }

    fun u16(): Int = need(2).short.toInt() and 0xFFFF

    fun i32(): Int = need(4).int

    fun i64(): Long = need(8).long

    /** Entero que debe estar entre dos valores, incluidos. */
    fun i32(allowed: IntRange): Int = i32().also { if (it !in allowed) throw malformed() }

    /** Valor de una lista cerrada, o rechazo si no está en ella. */
    fun <T : Any> oneOf(find: (Int) -> T?): T = find(byte()) ?: throw malformed()

    fun bytes(maximum: Int): ByteArray = take(i32(0..maximum))

    fun text(maximumBytes: Int): String = try {
        Charsets.UTF_8.newDecoder()
            .onMalformedInput(CodingErrorAction.REPORT)
            .onUnmappableCharacter(CodingErrorAction.REPORT)
            .decode(ByteBuffer.wrap(bytes(maximumBytes)))
            .toString()
    } catch (_: CharacterCodingException) {
        throw malformed()
    }

    /** Dónde empieza lo que queda, que puede ser grande y no conviene copiar. */
    fun rest(): Slice = Slice(payload, fields.position(), fields.remaining()).also { fields.position(fields.limit()) }

    fun end() {
        if (fields.hasRemaining()) throw malformed()
    }

    private fun take(count: Int): ByteArray = ByteArray(count).also { need(count).get(it) }

    private fun need(count: Int): ByteBuffer = if (fields.remaining() < count) throw malformed() else fields

    companion object {
        fun malformed() = LinkException(LinkProblem.PROTOCOL, "El otro equipo mandó un mensaje mal formado.")
    }
}

/** Parte de un mensaje, sin copiarla. */
class Slice(val array: ByteArray, val offset: Int, val length: Int) {
    fun toByteArray(): ByteArray = array.copyOfRange(offset, offset + length)

    companion object {
        val EMPTY = Slice(ByteArray(0), 0, 0)

        fun of(bytes: ByteArray) = Slice(bytes, 0, bytes.size)
    }
}
