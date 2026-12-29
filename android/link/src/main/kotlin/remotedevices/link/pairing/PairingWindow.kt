package remotedevices.link.pairing

import remotedevices.link.LinkException
import remotedevices.link.LinkProblem
import remotedevices.link.identity.PeerId
import remotedevices.link.messages.MessageType
import remotedevices.link.messages.Welcome
import remotedevices.link.transport.LinkClock
import remotedevices.link.transport.MessagePipe

/** El código que se muestra ahora. */
class PairingOffer internal constructor(val code: String, val attemptsLeft: Int, val millisecondsLeft: Long) {
    // El código no debe acabar en ningún registro.
    override fun toString() = "PairingOffer"
}

/**
 * Muestra un código durante un rato corto y con pocos intentos, y atiende a quien lo escriba. Fuera de eso nadie puede
 * emparejarse.
 *
 * @param clock Hora en milisegundos de un reloj que nunca retrocede.
 */
class PairingWindow(private val clock: () -> Long = { LinkClock.ticks / LinkClock.TICKS_PER_MILLISECOND }) {
    private var code: String? = null
    private var attemptsLeft = 0
    private var closesAt = 0L
    private var isBusy = false

    /** Lo que hay que mostrar, o nada si está cerrada. */
    val current: PairingOffer?
        @Synchronized get() = code?.takeIf { isOpen() }?.let { PairingOffer(it, attemptsLeft, closesAt - clock()) }

    /** Muestra un código nuevo. El anterior deja de valer. */
    @Synchronized
    fun open() {
        code = PairingCode.create()
        attemptsLeft = ATTEMPTS
        closesAt = clock() + OPEN_FOR
    }

    @Synchronized
    fun close() {
        code = null
    }

    /**
     * Atiende a quien pidió emparejarse. Bloquea el hilo hasta terminar.
     *
     * @param trust Guarda la confianza. Se llama solo si el otro demostró tener el código, y antes de decirle que sí.
     */
    fun accept(pipe: MessagePipe, me: PeerId, myName: String, trust: (PeerId) -> Unit) {
        val offered = begin()
        var isPaired = false
        try {
            pipe.write(MessageType.WELCOME, Welcome(myName).write())
            PairingExchange.asAgent(pipe, offered, me)
            trust(pipe.peer)
            isPaired = true
            pipe.write(MessageType.WELCOME, Welcome(myName).write())
        } finally {
            end(offered, isPaired)
        }
    }

    /** El intento se descuenta al empezar: cortar a la mitad no regala otro. */
    @Synchronized
    private fun begin(): String {
        val offered = code
        if (offered == null || !isOpen()) throw LinkException(LinkProblem.PAIRING_CLOSED, "No se está mostrando un código.")
        if (isBusy) throw LinkException(LinkProblem.BUSY, "Ya hay otro equipo emparejándose.")
        isBusy = true
        attemptsLeft--
        return offered
    }

    @Synchronized
    private fun end(offered: String, isPaired: Boolean) {
        isBusy = false
        if (code == offered && (isPaired || attemptsLeft == 0)) code = null
    }

    private fun isOpen() = code != null && clock() < closesAt && (attemptsLeft > 0 || isBusy)

    companion object {
        const val ATTEMPTS = 3
        const val OPEN_FOR = 120_000L
    }
}
