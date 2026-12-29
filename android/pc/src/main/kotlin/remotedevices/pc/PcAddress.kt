package remotedevices.pc

import remotedevices.link.transport.DEFAULT_PORT

/** Dirección de un PC: nombre o IP, y puerto si no es el normal. */
data class PcAddress(val host: String, val port: Int = DEFAULT_PORT) {
    override fun toString(): String = when {
        port == DEFAULT_PORT -> host
        ':' in host -> "[$host]:$port"
        else -> "$host:$port"
    }

    companion object {
        private val NAME = Regex("[A-Za-z0-9_]([A-Za-z0-9_-]{0,62})(\\.[A-Za-z0-9_-]{1,63})*\\.?")
        private val IPV6 = Regex("[0-9A-Fa-f:.]+(%[A-Za-z0-9_.-]+)?")
        private val NUMBERS = Regex("[0-9.]+")
        private val IPV4 = Regex("(\\d{1,3})\\.(\\d{1,3})\\.(\\d{1,3})\\.(\\d{1,3})")

        fun parse(text: String): PcAddress? {
            val typed = text.trim()

            // Una IPv6 lleva dos puntos por dentro: solo puede traer puerto si va entre corchetes.
            val colon = typed.lastIndexOf(':')
            val hasPort = colon > 0 && (typed.indexOf(':') == colon || typed[colon - 1] == ']')
            val port = if (hasPort) parsePort(typed.substring(colon + 1)) ?: return null else DEFAULT_PORT
            val host = (if (hasPort) typed.substring(0, colon) else typed).removePrefix("[").removeSuffix("]")
            return if (isHost(host)) PcAddress(host, port) else null
        }

        private fun parsePort(text: String): Int? =
            text.takeIf { it.length in 1..5 && it.all { digit -> digit in '0'..'9' } }?.toInt()?.takeIf { it in 1..65_535 }

        private fun isHost(host: String): Boolean = when {
            host.length > 253 -> false
            ':' in host -> IPV6.matches(host)
            // Una IP a medio escribir no es un nombre: buscarla en la red tardaría y diría otra cosa.
            NUMBERS.matches(host) -> IPV4.matchEntire(host)?.groupValues?.drop(1)?.all { it.toInt() <= 255 } == true
            else -> NAME.matches(host)
        }
    }
}
