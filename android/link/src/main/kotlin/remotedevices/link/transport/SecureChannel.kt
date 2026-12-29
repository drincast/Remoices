package remotedevices.link.transport

import org.bouncycastle.tls.TlsClientProtocol
import org.bouncycastle.tls.TlsFatalAlert
import org.bouncycastle.tls.TlsFatalAlertReceived
import org.bouncycastle.tls.TlsProtocol
import org.bouncycastle.tls.TlsServerProtocol
import remotedevices.link.LinkException
import remotedevices.link.LinkProblem
import remotedevices.link.identity.MachineIdentity
import remotedevices.link.identity.PeerId
import java.io.Closeable
import java.io.IOException
import java.io.InputStream
import java.io.OutputStream
import java.net.Socket

/**
 * Conexión cifrada con TLS 1.3 en la que los dos lados demostraron tener su clave. Aún no dice si se confía en el otro:
 * eso lo decide quien la usa, con [peer].
 */
class SecureChannel private constructor(
    private val socket: Socket,
    protocol: TlsProtocol,
    val peer: PeerId,
    /** Solo lo conocen los dos extremos de esta conexión. Quien se ponga en medio tendría dos valores distintos. */
    internal val binding: ByteArray,
) : Closeable {
    internal val input: InputStream = protocol.inputStream
    internal val output: OutputStream = protocol.outputStream

    /** Cuánto se espera al otro sin que mande nada. Pasado el límite, la conexión se da por rota. */
    internal fun setSilenceLimit(milliseconds: Int) {
        socket.soTimeout = milliseconds
    }

    /** Corta la red sin más. Es lo que despierta a quien esté leyendo o escribiendo. */
    override fun close() = closeQuietly(socket)

    companion object {
        /** Tiempo total para acordar el cifrado. Corta a quien abre conexiones y no dice nada. */
        const val HANDSHAKE_TIMEOUT = 10_000L

        /** Lado de quien se conecta. Bloquea el hilo hasta terminar. */
        fun connect(socket: Socket, identity: MachineIdentity): SecureChannel {
            val client = LinkTlsClient(identity)
            return open(socket, client.facts) { input, output -> TlsClientProtocol(input, output).also { it.connect(client) } }
        }

        /** Lado de quien recibe la conexión. Bloquea el hilo hasta terminar. */
        fun accept(socket: Socket, identity: MachineIdentity): SecureChannel {
            val server = LinkTlsServer(identity)
            return open(socket, server.facts) { input, output -> TlsServerProtocol(input, output).also { it.accept(server) } }
        }

        private fun open(socket: Socket, facts: TlsFacts, handshake: (InputStream, OutputStream) -> TlsProtocol): SecureChannel {
            try {
                socket.tcpNoDelay = true
                val protocol = Deadline.closing(socket, HANDSHAKE_TIMEOUT).use {
                    handshake(socket.getInputStream(), socket.getOutputStream())
                }
                val peer = facts.peer
                val binding = facts.binding
                if (peer == null || binding == null) throw LinkException(LinkProblem.PROTOCOL, "El otro equipo no se identificó.")
                return SecureChannel(socket, protocol, peer, binding)
            } catch (error: Exception) {
                closeQuietly(socket)
                throw when (error) {
                    is LinkException -> error
                    is TlsFatalAlert, is TlsFatalAlertReceived, is IllegalStateException, is IllegalArgumentException ->
                        LinkException(LinkProblem.PROTOCOL, "No se pudo abrir una conexión cifrada con el otro equipo.", error)
                    is IOException ->
                        LinkException(LinkProblem.UNREACHABLE, "No se pudo abrir una conexión cifrada con el otro equipo.", error)
                    else -> error
                }
            }
        }
    }
}

internal fun closeQuietly(closeable: Closeable) {
    try {
        closeable.close()
    } catch (_: IOException) {
        // Ya no se va a usar.
    }
}
