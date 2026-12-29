package remotedevices.phone

import org.junit.jupiter.api.AfterEach
import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Test
import org.junit.jupiter.api.io.TempDir
import remotedevices.link.LinkException
import remotedevices.link.LinkProblem
import remotedevices.link.identity.MachineIdentity
import remotedevices.link.identity.TrustedPeer
import remotedevices.link.messages.Hello
import remotedevices.link.messages.HelloIntent
import remotedevices.link.messages.MessageType
import remotedevices.link.messages.PayloadWriter
import remotedevices.link.messages.ScreenFrameShown
import remotedevices.link.messages.StartScreen
import remotedevices.link.pairing.PairingRequest
import remotedevices.link.transport.LinkSession
import remotedevices.link.transport.MessagePipe
import remotedevices.link.transport.SecureChannel
import remotedevices.testing.eventually
import java.io.File
import java.net.InetAddress
import java.net.Socket
import java.util.concurrent.CompletableFuture
import java.util.concurrent.TimeUnit

/** Quien se conecta al móvil con malas intenciones o con un programa mal hecho. */
class HostileViewerTest {
    @TempDir
    lateinit var folder: File

    private val phone by lazy { FakePhone(folder) }
    private val identity = MachineIdentity.create()

    @AfterEach
    fun close() = phone.close()

    @Test
    fun `a stranger learns nothing but that it is not paired`() {
        assertEquals(LinkProblem.NOT_PAIRED, problemOf { connect() })
        assertTrue(phone.notice.seen.isEmpty() && phone.screen.log.isEmpty())
    }

    @Test
    fun `an old program is told so`() {
        val old = Hello(HelloIntent.CONNECT, "x").write().also { it[0] = 1 }
        assertEquals(LinkProblem.VERSION, problemOf { greet(old) })
    }

    @Test
    fun `nonsense before entering is refused`() {
        val good = Hello(HelloIntent.CONNECT, "x").write()
        for (hello in listOf(ByteArray(0), good + ByteArray(4_000), good + 0, good.copyOf(good.size - 1))) {
            assertEquals(LinkProblem.PROTOCOL, problemOf { greet(hello) }, "${hello.size}")
        }
        for (type in listOf(MessageType.SCREEN_START, MessageType.KEY, 255)) {
            open().use { pipe ->
                pipe.write(type, StartScreen("", false, 30).write())
                assertEquals(LinkProblem.PROTOCOL, problemOf { pipe.expect(MessageType.WELCOME) }, "$type")
            }
        }
        assertTrue(phone.notice.seen.isEmpty())
    }

    @Test
    fun `nobody can ask for a lot of memory before entering`() {
        open().use { pipe ->
            pipe.write(MessageType.HELLO, ByteArray(5_000))
            assertTrue(problemOf { pipe.expect(MessageType.WELCOME) } in setOf(LinkProblem.PROTOCOL, LinkProblem.CLOSED))
        }
    }

    @Test
    fun `what does not speak TLS is cut and the next one enters`() {
        trust()
        Socket(InetAddress.getLoopbackAddress(), phone.host.port).use { socket ->
            socket.soTimeout = 5_000
            socket.getOutputStream().write("GET / HTTP/1.1\r\n\r\n".toByteArray())
            val answer = socket.getInputStream().readBytes()
            assertTrue(answer.size < 100, "Como mucho, una alerta de TLS.")
        }
        connect().close()
    }

    @Test
    fun `quiet connections from one address do not pile up`() {
        val quiet = List(4) { Socket(InetAddress.getLoopbackAddress(), phone.host.port) }
        Socket(InetAddress.getLoopbackAddress(), phone.host.port).use {
            it.soTimeout = 5_000
            assertEquals(-1, it.getInputStream().read(), "La quinta se corta sin atenderla.")
        }
        quiet.forEach(Socket::close)
        trust()
        eventually(true) { problemOf { connect().close() } == null }
    }

    @Test
    fun `an address that is not for this is not attended`() {
        FakePhone(File(folder, "other")) { false }.use { closed ->
            Socket(InetAddress.getLoopbackAddress(), closed.host.port).use {
                it.soTimeout = 5_000
                assertEquals(-1, it.getInputStream().read())
            }
        }
    }

    @Test
    fun `messages with something wrong end the connection`() {
        trust()
        val wrong = mapOf(
            "unknown type" to (200 to ByteArray(0)),
            "clipboard" to (MessageType.CLIPBOARD_SHARE to byteArrayOf(1)),
            "file" to (MessageType.FILE_OFFER to ByteArray(20)),
            "screen of its own" to (MessageType.SCREEN_LIST to ByteArray(4)),
            "short start" to (MessageType.SCREEN_START to ByteArray(3)),
            "too many frames" to (MessageType.SCREEN_START to StartScreen("", false, 1_000).write()),
            "stop with extra" to (MessageType.SCREEN_STOP to ByteArray(1)),
            "a picture nobody sent" to (MessageType.SCREEN_FRAME_SHOWN to ScreenFrameShown(1).write()),
            "key that does not exist" to (MessageType.KEY to byteArrayOf(99, 0, 0, 1, 0)),
            "control character" to (MessageType.TEXT to PayloadWriter().text("a\u0007").written),
            "release with extra" to (MessageType.INPUT_RELEASE to ByteArray(1)),
        )
        for ((name, message) in wrong) {
            val session = connect()
            val ended = CompletableFuture<LinkException>()
            session.onEnded(ended::complete)
            session.start { }
            session.post(message.first, message.second)
            val problem = ended.get(5, TimeUnit.SECONDS).problem
            assertTrue(problem == LinkProblem.PROTOCOL || problem == LinkProblem.CLOSED, "$name: $problem")
            eventually(null) { phone.host.activePeer }
        }
        assertTrue(phone.hands.done.isEmpty())
    }

    @Test
    fun `only one viewer at a time, and the same one can come back`() {
        trust()
        val first = connect()
        first.start { }
        val other = MachineIdentity.create()
        phone.peers.trust(TrustedPeer(other.id, "Otro", "", 0))
        assertEquals(LinkProblem.BUSY, problemOf { connect(other) })
        assertEquals("Visor", phone.host.activePeer)

        // Sin despedirse, como cuando se cae la red.
        val again = connect()
        eventually(true) { first.endedBy != null }
        eventually("Visor") { phone.host.activePeer }
        again.close()
        eventually(true) { problemOf { connect(other).close() } == null }
    }

    @Test
    fun `pairing needs the code to be on screen`() {
        assertEquals(LinkProblem.PAIRING_CLOSED, problemOf { open().use { PairingRequest.send(it, identity, "Visor", "12345678") } })
        phone.pairing.open()
        val code = phone.pairing.current!!.code
        open().use { PairingRequest.send(it, identity, "Visor", code) }
        connect().close()
        assertEquals(LinkProblem.PAIRING_CLOSED, problemOf { open().use { PairingRequest.send(it, identity, "Visor", code) } })
    }

    private fun trust() = phone.peers.trust(TrustedPeer(identity.id, "Visor", "", 0))

    private fun open(who: MachineIdentity = identity): MessagePipe {
        val pipe = MessagePipe(SecureChannel.connect(Socket(InetAddress.getLoopbackAddress(), phone.host.port), who))
        assertEquals(phone.identity.id, pipe.peer)
        return pipe
    }

    private fun greet(hello: ByteArray) = open().use { pipe ->
        pipe.write(MessageType.HELLO, hello)
        pipe.expect(MessageType.WELCOME)
    }

    private fun connect(who: MachineIdentity = identity): LinkSession {
        val pipe = open(who)
        pipe.write(MessageType.HELLO, Hello(HelloIntent.CONNECT, "Visor").write())
        pipe.expect(MessageType.WELCOME)
        return LinkSession(pipe)
    }

    private fun problemOf(action: () -> Unit): LinkProblem? = try {
        action()
        null
    } catch (error: LinkException) {
        error.problem
    }
}
