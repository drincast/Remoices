package remotedevices.pc

import org.junit.jupiter.api.AfterEach
import org.junit.jupiter.api.Assertions.assertArrayEquals
import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertNull
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Test
import org.junit.jupiter.api.assertThrows
import org.junit.jupiter.api.io.TempDir
import remotedevices.link.LinkException
import remotedevices.link.LinkProblem
import remotedevices.link.identity.MachineIdentity
import remotedevices.link.identity.PeerStore
import remotedevices.link.identity.TrustedPeer
import remotedevices.link.messages.CursorPosition
import remotedevices.link.messages.HeldKeys
import remotedevices.link.messages.InputState
import remotedevices.link.messages.PointerButton
import remotedevices.link.messages.RemoteKey
import remotedevices.link.messages.ScreenInfo
import remotedevices.link.messages.ScreenState
import remotedevices.link.messages.StartScreen
import remotedevices.testing.InteropProgram
import remotedevices.testing.eventually
import java.io.Closeable
import java.io.File
import java.util.concurrent.CompletableFuture
import java.util.concurrent.LinkedBlockingQueue
import java.util.concurrent.TimeUnit

/** El código de la app contra el agente de verdad, en C# y en otro proceso. */
class RealAgentTest {
    @TempDir
    lateinit var folder: File

    private val agent = InteropProgram()
    private val opened = mutableListOf<Closeable>()
    private val identity = MachineIdentity.create()
    private val phone by lazy { connector(identity, "Móvil ñ") }

    @AfterEach
    fun close() {
        opened.asReversed().forEach(Closeable::close)
        agent.close()
    }

    @Test
    fun `pairs and connects`() {
        val peer = pair()
        assertEquals(agent.id, peer.id.value)
        assertEquals("PC de prueba ñ", peer.name)
        assertEquals("127.0.0.1:${agent.port}", peer.address)
        assertEquals(identity.id.value, agent.ask("peers"))
        assertEquals("0", agent.ask("attempts"), "El código sirve una vez.")

        val connection = open(phone.connect(peer))
        assertEquals("PC de prueba ñ", connection.name)
        connection.start()
        eventually("Móvil ñ") { agent.ask("active") }
        eventually(true) { connection.roundTrip != null }
        connection.close()
        eventually("-") { agent.ask("active") }
    }

    @Test
    fun `sees the screen`() {
        val connection = open(phone.connect(pair()))
        val lists = LinkedBlockingQueue<List<ScreenInfo>>()
        val states = LinkedBlockingQueue<ScreenState>()
        val pointer = CompletableFuture<CursorPosition>()
        val shape = CompletableFuture<ByteArray>()
        connection.screen.onScreens = lists::add
        connection.screen.onState = states::add
        connection.screen.onCursorPosition = pointer::complete
        connection.screen.onCursorShape = { shape.complete(it.pixels.toByteArray()) }
        connection.start()

        assertEquals(
            listOf(ScreenInfo("one", "Pantalla 1", 320, 200, true), ScreenInfo("two", "Pantalla 2", 640, 400, false)),
            lists.poll(5, TimeUnit.SECONDS),
        )
        connection.screen.show(StartScreen("one", false, 60))
        repeat(8) { index ->
            if (index > 0) agent.ask("paint " + if (index % 2 == 0) "0000FF" else "FF0000")
            val frame = connection.screen.nextFrame()!!
            assertEquals(320 to 200, frame.width to frame.height)
            assertEquals(index == 0, frame.isKeyFrame)
            assertArrayEquals(byteArrayOf(0, 0, 0, 1), frame.data.toByteArray().copyOf(4))
        }
        assertEquals(CursorPosition(true, 10, 20, 320, 200), pointer.get(5, TimeUnit.SECONDS))
        assertArrayEquals(byteArrayOf(1, 2, 3, 4), shape.get(5, TimeUnit.SECONDS))

        connection.screen.show(StartScreen("two", false, 30))
        var frame = connection.screen.nextFrame()!!
        while (frame.width == 320) frame = connection.screen.nextFrame()!!
        assertEquals(640 to 400, frame.width to frame.height)
        assertTrue(frame.isKeyFrame)
        connection.screen.show(StartScreen("one", true, 30))
        while (frame.width == 640) frame = connection.screen.nextFrame()!!
        assertEquals(160 to 100, frame.width to frame.height, "Se pidió a la mitad.")
        assertEquals("one two one", agent.ask("opened"))

        connection.close()
        assertNull(connection.screen.nextFrame())
    }

    @Test
    fun `handles the pointer and the keyboard`() {
        val connection = open(phone.connect(pair()))
        val states = LinkedBlockingQueue<InputState>()
        connection.input.onState = states::add
        connection.start()
        connection.screen.show(StartScreen("two", false, 30))

        with(connection.input) {
            move(0.5, 0.25)
            press(PointerButton.LEFT, true, 0.5, 0.25)
            press(PointerButton.LEFT, false, 1.0, 1.0)
            turn(0.0, -1.0, 1.0, 1.0)
            type("¿Qué tal,\n ñandú? 😀")
            tap(RemoteKey.ENTER)
            tap('c', HeldKeys.CONTROL)
        }
        val expected = listOf(
            "two:(50,25)", "two:(50,25)", "+Left", "two:(100,100)", "-Left", "two:(100,100)", "wheel(0,-120)",
            "«¿Qué tal, ñandú? 😀»", "+Enter", "-Enter", "+Control", "+c", "-c", "-Control",
        ).joinToString(" ")
        eventually(expected) { agent.ask("input").replace("ControlLeft", "Control") }

        connection.input.press(PointerButton.RIGHT, true, 0.0, 0.0)
        eventually(true) { agent.ask("input").endsWith("+Right") }
        connection.close()
        eventually(true) { agent.ask("input").endsWith("-Right") }
        assertTrue(states.isEmpty(), "Solo avisa cuando algo le impide manejar el PC.")
    }

    @Test
    fun `three wrong codes close the door`() {
        val code = agent.newCode()
        val wrong = (if (code[0] == '0') "1" else "0") + code.drop(1)
        for (left in listOf("2", "1", "0")) {
            assertEquals(LinkProblem.WRONG_CODE, problemOf { phone.pair(address, wrong) })
            eventually(left) { agent.ask("attempts") }
        }
        assertEquals(LinkProblem.PAIRING_CLOSED, problemOf { phone.pair(address, code) })
        assertEquals("", agent.ask("peers"))
        assertEquals(emptyList<TrustedPeer>(), phone.known.all)
    }

    @Test
    fun `the right code always works`() {
        repeat(6) { pair() }
        assertEquals(identity.id.value, agent.ask("peers"))
        assertEquals(1, phone.known.all.size)
    }

    @Test
    fun `only paired machines enter`() {
        val peer = pair()
        val stranger = connector(MachineIdentity.create(), "Extraño")
        assertEquals(LinkProblem.NOT_PAIRED, problemOf { stranger.connect(peer) })

        val connection = open(phone.connect(peer))
        val ended = endOf(connection)
        connection.start()
        eventually("Móvil ñ") { agent.ask("active") }
        agent.ask("forget")
        assertEquals(LinkProblem.NOT_PAIRED, ended.get(5, TimeUnit.SECONDS).problem)
        assertEquals(LinkProblem.NOT_PAIRED, problemOf { phone.connect(peer) })
    }

    @Test
    fun `another machine in the same address is told apart`() {
        val peer = pair()
        val impostor = peer.copy(id = MachineIdentity.create().id)
        assertEquals(LinkProblem.WRONG_MACHINE, problemOf { phone.connect(impostor) })
        eventually("-") { agent.ask("active") }
    }

    @Test
    fun `one at a time, and the PC can cut`() {
        val peer = pair()
        val other = connector(MachineIdentity.create(), "Otro")
        val otherPeer = other.pair(address, agent.newCode())
        val connection = open(phone.connect(peer))
        val ended = endOf(connection)
        connection.start()
        eventually("Móvil ñ") { agent.ask("active") }
        assertEquals(LinkProblem.BUSY, problemOf { other.connect(otherPeer) })

        agent.ask("cut")
        assertEquals(LinkProblem.CLOSED, ended.get(5, TimeUnit.SECONDS).problem)
        eventually("-") { agent.ask("active") }
        open(other.connect(otherPeer))
    }

    @Test
    fun `recognizes the PC after it restarts`() {
        val peer = pair()
        agent.restart()
        assertEquals(peer.id.value, agent.id)
        open(phone.connect(PeerStore(File(folder, "Móvil ñ")).find(peer.id)!!)).start()
        eventually("Móvil ñ") { agent.ask("active") }
    }

    @Test
    fun `an attempt can be left halfway`() {
        val attempt = Attempt()
        val nobody = java.net.ServerSocket(0, 1, java.net.InetAddress.getLoopbackAddress())
        opened += nobody
        val done = CompletableFuture.supplyAsync {
            runCatching { phone.pair(PcAddress("127.0.0.1", nobody.localPort), "12345678", attempt) }.exceptionOrNull()
        }
        nobody.accept().use {
            attempt.close()
            assertTrue(done.get(5, TimeUnit.SECONDS) is java.util.concurrent.CancellationException)
        }
    }

    @Test
    fun `nobody there`() {
        val closed = java.net.ServerSocket(0).use { it.localPort }
        assertEquals(LinkProblem.UNREACHABLE, problemOf { phone.pair(PcAddress("127.0.0.1", closed), "12345678") })
        assertEquals(LinkProblem.UNREACHABLE, problemOf { phone.pair(PcAddress("no-existe.invalid"), "12345678") })
    }

    private val address get() = PcAddress("127.0.0.1", agent.port)

    private fun pair() = phone.pair(address, agent.newCode())

    private fun connector(identity: MachineIdentity, name: String) = PcConnector(identity, PeerStore(File(folder, name)), name)

    private fun open(connection: PcConnection) = connection.also { opened += it }
}

internal fun endOf(connection: PcConnection) = CompletableFuture<LinkException>().also { connection.onEnded(it::complete) }

internal fun problemOf(action: () -> Unit): LinkProblem = assertThrows<LinkException>(action).problem
