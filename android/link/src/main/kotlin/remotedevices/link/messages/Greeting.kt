package remotedevices.link.messages

import remotedevices.link.LinkException
import remotedevices.link.LinkProblem
import remotedevices.link.identity.PeerName

enum class HelloIntent(val code: Int) {
    CONNECT(1),
    PAIR(2),
    ;

    companion object {
        fun find(code: Int): HelloIntent? = entries.find { it.code == code }
    }
}

/** Primer mensaje de quien se conecta. */
data class Hello(val intent: HelloIntent, val name: String) {
    fun write(): ByteArray = PayloadWriter().u16(PROTOCOL_VERSION).byte(intent.code).text(name).written

    companion object {
        /** Cambia cuando dos versiones ya no se entienden. */
        const val PROTOCOL_VERSION = 2

        fun read(message: Message): Hello = message.parse {
            if (u16() != PROTOCOL_VERSION) {
                // Lo que sigue puede tener otra forma en otra versión.
                throw LinkException(LinkProblem.VERSION, "El otro equipo usa otra versión de RemoteDevices.")
            }
            Hello(oneOf(HelloIntent::find), PeerName.clean(text(PeerName.MAXIMUM_BYTES)))
        }
    }
}

/** El otro equipo deja entrar. */
data class Welcome(val name: String) {
    fun write(): ByteArray = PayloadWriter().text(name).written

    companion object {
        fun read(message: Message): Welcome = message.parse { Welcome(PeerName.clean(text(PeerName.MAXIMUM_BYTES))) }
    }
}

/** Qué clase de equipo comparte su pantalla. Lo dice solo un móvil, y es lo primero que manda después de dejar entrar. */
enum class DeviceKind(val code: Int) {
    COMPUTER(0),
    PHONE(1),
    ;

    fun write(): ByteArray = PayloadWriter().byte(code).written

    companion object {
        fun read(message: Message): DeviceKind = message.parse { oneOf { code -> entries.find { it.code == code } } }
    }
}

/** El otro equipo no deja entrar, o se despide, y por qué. */
data class Refused(val problem: LinkProblem) {
    fun write(): ByteArray = PayloadWriter().byte(problem.ordinal).written

    companion object {
        fun read(message: Message): Refused = message.parse { Refused(oneOf(LinkProblem.entries::getOrNull)) }
    }
}
