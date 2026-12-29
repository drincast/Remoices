package remotedevices.link

import remotedevices.link.identity.MachineIdentity
import remotedevices.link.transport.LinkSession
import remotedevices.link.transport.MessagePipe
import remotedevices.link.transport.SecureChannel
import java.io.Closeable
import java.net.InetAddress
import java.net.ServerSocket
import java.net.Socket
import java.util.concurrent.CompletableFuture
import java.util.concurrent.ExecutionException
import kotlin.concurrent.thread

/** Dos equipos de este mismo código, conectados por la red de este PC. */
class LinkPair(val agent: MessagePipe, val viewer: MessagePipe) : Closeable {
    override fun close() {
        agent.close()
        viewer.close()
    }

    companion object {
        val agentIdentity = MachineIdentity.create()
        val viewerIdentity = MachineIdentity.create()

        fun open(): LinkPair {
            ServerSocket(0, 1, InetAddress.getLoopbackAddress()).use { listener ->
                val agent = background { MessagePipe(SecureChannel.accept(listener.accept(), agentIdentity)) }
                val viewer = MessagePipe(SecureChannel.connect(Socket(listener.inetAddress, listener.localPort), viewerIdentity))
                return LinkPair(agent.result(), viewer)
            }
        }

        fun <T> background(work: () -> T): CompletableFuture<T> {
            val result = CompletableFuture<T>()
            thread(isDaemon = true) {
                try {
                    result.complete(work())
                } catch (error: Throwable) {
                    result.completeExceptionally(error)
                }
            }
            return result
        }
    }
}

/** Espera el resultado, y si falló lanza la causa y no su envoltorio. */
fun <T> CompletableFuture<T>.result(): T = try {
    get()
} catch (error: ExecutionException) {
    throw error.cause!!
}

fun LinkSession.endedReason(): CompletableFuture<LinkException> = CompletableFuture<LinkException>().also { onEnded(it::complete) }

fun problemOf(action: () -> Unit): LinkProblem? = try {
    action()
    null
} catch (error: LinkException) {
    error.problem
}
