package remotedevices.link.identity

import java.security.MessageDigest

/** Huella de la clave pública de un equipo: SHA-256 en hexadecimal. Es lo único que lo identifica. */
@JvmInline
value class PeerId private constructor(val value: String) {
    override fun toString() = value

    companion object {
        private val VALID = Regex("[0-9a-f]{64}")

        /** @param encoded La clave pública tal como va en un certificado (SubjectPublicKeyInfo en DER). */
        fun fromPublicKey(encoded: ByteArray) = PeerId(Hex.encode(MessageDigest.getInstance("SHA-256").digest(encoded)))

        fun parse(text: String): PeerId? = if (VALID.matches(text)) PeerId(text) else null
    }
}

internal object Hex {
    private const val DIGITS = "0123456789abcdef"

    fun encode(bytes: ByteArray): String = buildString(bytes.size * 2) {
        for (byte in bytes) append(DIGITS[(byte.toInt() shr 4) and 0xF]).append(DIGITS[byte.toInt() and 0xF])
    }
}
