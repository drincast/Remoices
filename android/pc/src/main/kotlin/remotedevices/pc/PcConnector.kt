package remotedevices.pc

import remotedevices.link.LinkException
import remotedevices.link.LinkProblem
import remotedevices.link.identity.MachineIdentity
import remotedevices.link.identity.PeerStore
import remotedevices.link.identity.TrustedPeer
import remotedevices.link.messages.Hello
import remotedevices.link.messages.HelloIntent
import remotedevices.link.messages.MessageType
import remotedevices.link.messages.Welcome
import remotedevices.link.pairing.PairingRequest
import remotedevices.link.transport.Deadline
import remotedevices.link.transport.LinkSession
import remotedevices.link.transport.MessagePipe
import remotedevices.link.transport.SecureChannel
import java.io.Closeable
import java.io.IOException
import java.net.InetSocketAddress
import java.net.Socket
import java.util.concurrent.CancellationException

/** Permite dejar un intento a la mitad desde otro hilo: cancelar es cerrar la conexión. */
class Attempt : Closeable {
    private var socket: Socket? = null

    @get:Synchronized
    var isCancelled = false
        private set

    @Synchronized
    override fun close() {
        isCancelled = true
        socket?.close()
    }

    @Synchronized
    internal fun use(socket: Socket) {
        if (isCancelled) throw CancellationException()
        this.socket = socket
    }

    /** La conexión ya es de otro: cancelar no la toca. */
    @Synchronized
    internal fun release() {
        if (isCancelled) throw CancellationException()
        socket = null
    }
}

/**
 * Habla con el agente de un PC. Antes de decirle nada comprueba que sea el que se emparejó. Todo bloquea el hilo que lo usa.
 *
 * @param identity Clave de este equipo.
 * @param known PC emparejados.
 * @param name Nombre con el que se presenta.
 */
class PcConnector(private val identity: MachineIdentity, val known: PeerStore, private val name: String) {
    /** Se empareja con un PC y lo guarda. */
    fun pair(address: PcAddress, code: String, attempt: Attempt = Attempt()): TrustedPeer = greet(address, attempt) { pipe ->
        val otherName = PairingRequest.send(pipe, identity, name, code)
        TrustedPeer(pipe.peer, otherName, address.toString(), System.currentTimeMillis()).also {
            known.trust(it)
            pipe.close()
        }
    }

    /** Abre la conexión con un PC emparejado. */
    fun connect(peer: TrustedPeer, attempt: Attempt = Attempt()): PcConnection {
        val address = PcAddress.parse(peer.address)
            ?: throw LinkException(LinkProblem.UNREACHABLE, "No se sabe la dirección del PC.")
        return greet(address, attempt) { pipe ->
            if (pipe.peer != peer.id) throw LinkException(LinkProblem.WRONG_MACHINE, "Responde un PC distinto del que se emparejó.")
            pipe.write(MessageType.HELLO, Hello(HelloIntent.CONNECT, name).write())
            val welcome = Welcome.read(pipe.expect(MessageType.WELCOME))
            attempt.release()
            PcConnection(LinkSession(pipe), welcome.name)
        }
    }

    private fun <T> greet(address: PcAddress, attempt: Attempt, greeting: (MessagePipe) -> T): T {
        val socket = Socket()
        try {
            attempt.use(socket)
            open(socket, address)
            return Deadline.closing(socket, GREETING_TIMEOUT).use {
                greeting(MessagePipe(SecureChannel.connect(socket, identity)))
            }
        } catch (error: Exception) {
            socket.close()
            if (attempt.isCancelled) throw CancellationException()
            throw error
        }
    }

    private fun open(socket: Socket, address: PcAddress) = try {
        socket.connect(InetSocketAddress(address.host, address.port), CONNECT_TIMEOUT)
    } catch (error: IOException) {
        throw LinkException(LinkProblem.UNREACHABLE, "No responde nadie en $address.", error)
    } catch (error: IllegalArgumentException) {
        throw LinkException(LinkProblem.UNREACHABLE, "No responde nadie en $address.", error)
    }

    private companion object {
        const val CONNECT_TIMEOUT = 8_000

        // El PC puede tardar un poco en sus cuentas, y no más: nadie escribe nada durante el acuerdo.
        const val GREETING_TIMEOUT = 20_000L
    }
}
