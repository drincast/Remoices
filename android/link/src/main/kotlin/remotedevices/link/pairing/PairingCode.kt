package remotedevices.link.pairing

import java.security.SecureRandom

/** Código de ocho cifras que se lee en un equipo y se escribe en el otro. */
object PairingCode {
    const val LENGTH = 8

    fun create(): String {
        val random = SecureRandom()
        return String(CharArray(LENGTH) { '0' + random.nextInt(10) })
    }

    /** En dos grupos, más fácil de copiar a mano. */
    fun display(code: String): String = "${code.take(LENGTH / 2)} ${code.drop(LENGTH / 2)}"

    /** Quita los espacios que la persona haya escrito. Nada si no son ocho cifras. */
    fun parse(typed: String): String? =
        typed.filter { !it.isWhitespace() && it != '-' }.takeIf { it.length == LENGTH && it.all { digit -> digit in '0'..'9' } }
}
