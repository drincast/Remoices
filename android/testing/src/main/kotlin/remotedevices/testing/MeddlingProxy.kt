package remotedevices.testing

import java.io.Closeable
import java.io.DataInputStream
import java.io.IOException
import java.net.InetAddress
import java.net.ServerSocket
import java.net.Socket
import java.util.concurrent.CopyOnWriteArrayList
import kotlin.concurrent.thread

/** Alguien en medio de la red que ve pasar los registros de TLS y puede cambiarlos, repetirlos o tirarlos. */
class MeddlingProxy(private val targetPort: Int) : Closeable {
    private val listener = ServerSocket(0, 10, InetAddress.getLoopbackAddress())
    private val sockets = CopyOnWriteArrayList<Socket>()

    /** Recibe cada registro de quien se conecta y devuelve lo que debe llegar al otro. */
    @Volatile
    var fromViewer: (ByteArray) -> List<ByteArray> = { listOf(it) }

    @Volatile
    var fromAgent: (ByteArray) -> List<ByteArray> = { listOf(it) }

    /** Todo lo que pasó, en los dos sentidos. */
    val seen = CopyOnWriteArrayList<ByteArray>()

    val port: Int get() = listener.localPort

    init {
        thread(isDaemon = true) {
            try {
                while (true) {
                    val viewer = listener.accept()
                    val agent = Socket(InetAddress.getLoopbackAddress(), targetPort)
                    sockets += listOf(viewer, agent)
                    relay(viewer, agent) { fromViewer(it) }
                    relay(agent, viewer) { fromAgent(it) }
                }
            } catch (_: IOException) {
                // Se cerró.
            }
        }
    }

    override fun close() {
        listener.close()
        sockets.forEach { it.close() }
    }

    private fun relay(from: Socket, to: Socket, change: (ByteArray) -> List<ByteArray>) = thread(isDaemon = true) {
        try {
            val input = DataInputStream(from.getInputStream())
            while (true) {
                val header = ByteArray(HEADER)
                input.readFully(header)
                val length = ((header[3].toInt() and 0xFF) shl 8) or (header[4].toInt() and 0xFF)
                val record = header.copyOf(HEADER + length)
                input.readFully(record, HEADER, length)
                seen += record
                change(record).forEach(to.getOutputStream()::write)
            }
        } catch (_: IOException) {
            from.close()
            to.close()
        }
    }

    companion object {
        private const val HEADER = 5

        /** Tipo de registro con datos cifrados. */
        const val APPLICATION_DATA: Byte = 23
    }
}
