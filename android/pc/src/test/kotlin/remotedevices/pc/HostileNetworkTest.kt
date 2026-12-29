package remotedevices.pc

import org.junit.jupiter.api.AfterEach
import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertFalse
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Test
import org.junit.jupiter.api.io.TempDir
import org.junit.jupiter.params.ParameterizedTest
import org.junit.jupiter.params.provider.ValueSource
import remotedevices.link.LinkException
import remotedevices.link.LinkProblem
import remotedevices.link.identity.MachineIdentity
import remotedevices.link.identity.PeerStore
import remotedevices.link.identity.TrustedPeer
import remotedevices.link.messages.Hello
import remotedevices.link.messages.HelloIntent
import remotedevices.link.messages.MessageType
import remotedevices.link.transport.MessagePipe
import remotedevices.link.transport.SecureChannel
import remotedevices.testing.InteropProgram
import remotedevices.testing.MeddlingProxy
import remotedevices.testing.eventually
import java.io.File
import java.io.IOException
import java.net.InetAddress
import java.net.ServerSocket
import java.net.Socket
import java.security.SecureRandom
import java.security.cert.X509Certificate
import java.util.concurrent.TimeUnit
import javax.net.ssl.SSLContext
import javax.net.ssl.SSLSocket
import javax.net.ssl.X509TrustManager
import kotlin.concurrent.thread

/** Alguien en la red, o en el otro extremo, que no juega limpio. El otro lado es siempre el agente de verdad. */
class HostileNetworkTest {
    @TempDir
    lateinit var folder: File

    private val agent = InteropProgram()
    private val proxy = MeddlingProxy(agent.port)
    private val phone by lazy { PcConnector(MachineIdentity.create(), PeerStore(File(folder, "peers")), "Móvil") }

    @AfterEach
    fun close() {
        proxy.close()
        agent.close()
    }

    @Test
    fun `nothing readable travels`() {
        connected { connection ->
            connection.input.type("contraseña secreta")
            eventually("«contraseña secreta»") { agent.ask("input") }
        }
        val seen = proxy.seen.fold(ByteArray(0), ByteArray::plus).toString(Charsets.ISO_8859_1)
        for (secret in listOf("secreta", "Móvil", "one", "Pantalla")) {
            assertFalse(secret.toByteArray().toString(Charsets.ISO_8859_1) in seen, secret)
        }
    }

    @ParameterizedTest
    @ValueSource(strings = ["altered", "repeated", "dropped"])
    fun `what a phone sends cannot be touched`(how: String) = connected { connection ->
        val ended = endOf(connection)
        proxy.fromViewer = meddle(how)
        repeat(3) { connection.input.type("hola$it") }
        ended.get(8, TimeUnit.SECONDS)
        eventually("-") { agent.ask("active") }
        val typed = agent.ask("input")
        assertTrue(typed in setOf("", "«hola0»", "«hola0» «hola1»"), typed)
    }

    @ParameterizedTest
    @ValueSource(strings = ["altered", "repeated", "dropped"])
    fun `what the PC sends cannot be touched`(how: String) = connected { connection ->
        val ended = endOf(connection)
        proxy.fromAgent = meddle(how)
        val problem = ended.get(8, TimeUnit.SECONDS).problem
        assertTrue(problem == LinkProblem.CLOSED || problem == LinkProblem.PROTOCOL, "$problem")
        eventually("-") { agent.ask("active") }
    }

    /** Con el código correcto y todo, cada lado está en una conexión distinta y el acuerdo no sale. */
    @Test
    fun `someone in the middle cannot pass the code along`() {
        val intruder = MachineIdentity.create()
        ServerSocket(0, 1, InetAddress.getLoopbackAddress()).use { fake ->
            thread(isDaemon = true) {
                val toPhone = MessagePipe(SecureChannel.accept(fake.accept(), intruder))
                val toAgent = dial(intruder)
                thread(isDaemon = true) { copy(toAgent, toPhone) }
                copy(toPhone, toAgent)
            }
            val code = agent.newCode()
            assertEquals(LinkProblem.WRONG_CODE, problemOf { phone.pair(PcAddress("127.0.0.1", fake.localPort), code) })
        }
        eventually("2") { agent.ask("attempts") }
        assertEquals("", agent.ask("peers"))
        assertEquals(emptyList<TrustedPeer>(), phone.known.all)
    }

    @Test
    fun `the agent survives whoever does not speak its language`() {
        val identity = MachineIdentity.create()
        for (bytes in listOf("GET / HTTP/1.1\r\n\r\n".toByteArray(), byteArrayOf(22, 3, 1, 127, 127), ByteArray(0))) {
            Socket(InetAddress.getLoopbackAddress(), agent.port).use {
                it.getOutputStream().write(bytes)
                it.shutdownOutput()
                readToEnd(it)
            }
        }
        val badHello = Hello(HelloIntent.PAIR, "x").write().also { it[0] = 9 }
        dial(identity).use {
            it.write(MessageType.HELLO, badHello)
            assertEquals(LinkProblem.VERSION, problemOf { it.expect(MessageType.WELCOME) })
        }
        dial(identity).use {
            it.write(MessageType.HELLO, byteArrayOf(2, 0))
            assertEquals(LinkProblem.PROTOCOL, problemOf { it.expect(MessageType.WELCOME) })
        }
        dial(identity).use {
            it.write(MessageType.HELLO, ByteArray(5000))
            val problem = problemOf { it.expect(MessageType.WELCOME) }
            assertTrue(problem == LinkProblem.PROTOCOL || problem == LinkProblem.CLOSED, "$problem")
        }
        dial(identity).use {
            it.write(MessageType.KEY, ByteArray(5))
            assertEquals(LinkProblem.PROTOCOL, problemOf { it.expect(MessageType.WELCOME) })
        }
        connected { }
    }

    /** Aquí el TLS es el de Java, ajeno a los dos programas. */
    @ParameterizedTest
    @ValueSource(strings = ["TLSv1.3", "TLSv1.2"])
    fun `the agent wants a certificate and the last TLS`(version: String) {
        try {
            anyTls().socketFactory.createSocket(InetAddress.getLoopbackAddress(), agent.port).use { socket ->
                (socket as SSLSocket).enabledProtocols = arrayOf(version)
                socket.soTimeout = 5000
                socket.startHandshake()
                assertEquals(-1, socket.inputStream.read())
            }
        } catch (_: IOException) {
            // En TLS 1.3 quien llama puede creer que entró; quien decide es el agente.
        }
        assertEquals("-", agent.ask("active"))
        connected { }
    }

    private fun connected(check: (PcConnection) -> Unit) {
        val peer = phone.pair(PcAddress("127.0.0.1", proxy.port), agent.newCode())
        phone.connect(peer).use {
            it.start()
            eventually("Móvil") { agent.ask("active") }
            eventually(true) { it.roundTrip != null }
            check(it)
        }
    }

    private fun meddle(how: String): (ByteArray) -> List<ByteArray> {
        var first = true
        return { record ->
            val touched = first
            first = false
            when {
                !touched -> listOf(record)
                how == "altered" -> listOf(record.also { it[it.size - 3] = (it[it.size - 3].toInt() xor 1).toByte() })
                how == "repeated" -> listOf(record, record)
                else -> emptyList()
            }
        }
    }

    private fun dial(identity: MachineIdentity) =
        MessagePipe(SecureChannel.connect(Socket(InetAddress.getLoopbackAddress(), agent.port), identity))

    private fun copy(from: MessagePipe, to: MessagePipe) {
        try {
            while (true) {
                val message = from.read()
                to.write(message.type, message.payload)
            }
        } catch (_: LinkException) {
            to.close()
        }
    }

    private fun readToEnd(socket: Socket) = try {
        socket.soTimeout = 5000
        while (socket.getInputStream().read() >= 0) continue
    } catch (_: IOException) {
        // También cuenta como cerrado.
    }
}

/** Un TLS que acepta cualquier certificado y no enseña ninguno. */
internal fun anyTls(): SSLContext = SSLContext.getInstance("TLS").apply {
    val trusting = object : X509TrustManager {
        override fun checkClientTrusted(chain: Array<X509Certificate>, type: String) = Unit
        override fun checkServerTrusted(chain: Array<X509Certificate>, type: String) = Unit
        override fun getAcceptedIssuers() = emptyArray<X509Certificate>()
    }
    init(null, arrayOf(trusting), SecureRandom())
}
