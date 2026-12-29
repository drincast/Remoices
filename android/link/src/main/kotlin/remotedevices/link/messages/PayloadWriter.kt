package remotedevices.link.messages

import java.io.ByteArrayOutputStream

/** Escribe los campos de un mensaje, en el mismo orden en que se leen. Enteros en little endian. */
class PayloadWriter {
    private val buffer = ByteArrayOutputStream()

    val written: ByteArray get() = buffer.toByteArray()

    fun byte(value: Int): PayloadWriter = little(value.toLong(), 1)

    fun flag(value: Boolean): PayloadWriter = byte(if (value) 1 else 0)

    fun u16(value: Int): PayloadWriter = little(value.toLong(), 2)

    fun i32(value: Int): PayloadWriter = little(value.toLong(), 4)

    fun i64(value: Long): PayloadWriter = little(value, 8)

    /** Longitud y contenido. */
    fun bytes(value: ByteArray): PayloadWriter = i32(value.size).raw(value)

    /** Contenido hasta el final del mensaje, sin longitud. */
    fun raw(value: ByteArray): PayloadWriter = apply { buffer.write(value, 0, value.size) }

    fun text(value: String): PayloadWriter = bytes(value.toByteArray(Charsets.UTF_8))

    private fun little(value: Long, count: Int): PayloadWriter = apply {
        for (index in 0 until count) buffer.write((value shr (8 * index)).toInt() and 0xFF)
    }
}
