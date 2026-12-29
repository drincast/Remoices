package remotedevices.phone

import org.junit.jupiter.api.AfterEach
import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertFalse
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Test
import org.junit.jupiter.api.io.TempDir
import remotedevices.link.identity.PeerId
import remotedevices.link.messages.InputState
import remotedevices.link.messages.PointerPlace
import remotedevices.link.messages.ScreenState
import remotedevices.phone.input.Spot
import remotedevices.testing.InteropProgram
import remotedevices.testing.eventually
import java.io.File
import java.security.MessageDigest

/** El lado del móvil contra el visor de verdad, en C# y en otro proceso. */
class RealViewerTest {
    @TempDir
    lateinit var folder: File

    private val viewer = InteropProgram(isViewer = true)
    private val phone by lazy { FakePhone(folder) }

    private val seen get() = viewer.ask("seen").split('|').filter(String::isNotEmpty)

    @AfterEach
    fun close() {
        viewer.close()
        phone.close()
    }

    @Test
    fun `pairs, connects and says that it is a phone`() {
        assertEquals("PairingClosed", viewer.ask("pair ${phone.address} 12345678"))
        connect()
        assertEquals(viewer.id, phone.peers.all.single().id.value)
        assertEquals("Visor de prueba ñ", phone.peers.all.single().name)
        eventually(listOf("Phone", "Móvil 1080x2400")) { seen }
        assertEquals("Visor de prueba ñ", phone.host.activePeer)

        viewer.ask("close")
        eventually(null) { phone.host.activePeer }
        assertEquals(listOf("Visor de prueba ñ", "-"), phone.notice.seen)
    }

    @Test
    fun `a wrong code does not pair`() {
        phone.pairing.open()
        val code = phone.pairing.current!!.code
        val wrong = (if (code[0] == '1') '2' else '1') + code.drop(1)
        repeat(3) { assertEquals("WrongCode", viewer.ask("pair ${phone.address} $wrong")) }
        assertEquals("PairingClosed", viewer.ask("pair ${phone.address} $code"))
        assertTrue(phone.peers.all.isEmpty())
    }

    @Test
    fun `sends the screen whole and in order`() {
        connect()
        viewer.ask("show full")
        val pictures = List(12) { index -> ByteArray(if (index == 0) 300_000 else 1_000 + index) { (it * 7 + index).toByte() } }
        pictures.forEach(phone.screen::paint)
        val expected = pictures.mapIndexed { index, picture -> "${if (index == 0) "Key" else "Delta"} ${picture.size} ${hash(picture)}" }
        eventually(expected) { seen.filter { it.startsWith("Key") || it.startsWith("Delta") } }
        assertEquals(1, seen.count("Showing"::equals))

        viewer.ask("stop")
        eventually("close") { phone.screen.log.last() }
        viewer.ask("show half")
        phone.screen.paint(byteArrayOf(1))
        eventually(true) { "open 1080x2400 half" in phone.screen.log }
        eventually(true) { seen.lastOrNull().orEmpty().startsWith("Key 1 ") }
    }

    @Test
    fun `turning the phone starts the picture again with its new size`() {
        connect()
        viewer.ask("show full")
        phone.screen.paint(byteArrayOf(1))
        eventually(true) { seen.lastOrNull().orEmpty().startsWith("Key 1 ") }
        phone.screen.turn()
        phone.screen.paint(byteArrayOf(1, 2))
        eventually(true) { seen.lastOrNull().orEmpty().startsWith("Key 2 ") }
        assertTrue("Móvil 2400x1080" in seen)
        assertEquals("open 2400x1080", phone.screen.log.last { it.startsWith("open") })
    }

    @Test
    fun `a screen that cannot be seen is told and comes back on its own`() {
        connect()
        phone.screen.unavailable = ScreenState.PROTECTED
        viewer.ask("show full")
        eventually(true) { seen.lastOrNull() == "Protected" }
        phone.screen.unavailable = null
        phone.screen.paint(byteArrayOf(1))
        eventually(true) { seen.lastOrNull().orEmpty().startsWith("Key 1 ") }
        assertTrue("Showing" in seen)
    }

    @Test
    fun `a slow viewer gets lighter pictures, and the best one when all is calm`() {
        connect()
        viewer.ask("slow 250")
        viewer.ask("show full")
        repeat(6) { phone.screen.paint(byteArrayOf(it.toByte())) }
        eventually(true) { phone.screen.log.any { it == "qp 27" || it == "qp 30" } }
        eventually("qp 24") { phone.screen.log.last() }
    }

    @Test
    fun `the mouse is a finger`() {
        connect()
        viewer.ask("button Left down 0 0.5")
        viewer.ask("move 0.5 0.5")
        viewer.ask("move 1 0.5")
        viewer.ask("button Left up 1 0.5")
        eventually(true) { phone.hands.strokes.lastOrNull()?.isLast == true }
        val strokes = phone.hands.strokes
        val middle = PointerPlace.MAXIMUM / 2 + 1
        assertEquals(Spot(0, middle), strokes.first().spots.first())
        assertEquals(Spot(PointerPlace.MAXIMUM, middle), strokes.last().spots.last())
        assertEquals(1, strokes.count { it.isFirst })
        strokes.zipWithNext().forEach { (one, next) -> assertEquals(one.spots.last(), next.spots.first()) }
    }

    @Test
    fun `the other buttons and the keys do what they do on a phone`() {
        connect()
        viewer.ask("button Right down 0 0")
        viewer.ask("button Right up 0 0")
        viewer.ask("button Middle down 0 0")
        viewer.ask("tap PhoneRecents")
        viewer.ask("tap Escape")
        viewer.ask("tap Enter")
        viewer.ask("control a")
        viewer.ask("type ñandú 🙂")
        viewer.ask("turn 0 -1")
        eventually(listOf("BACK", "HOME", "RECENTS", "BACK", "ENTER 0", "'a' 2", "type ñandú 🙂")) { phone.hands.done.toList() }
        eventually(true) { phone.hands.strokes.lastOrNull()?.isLast == true }
        assertTrue(phone.hands.strokes[0].spots.let { it.last().y < it.first().y }, "Bajar con la rueda es subir el dedo.")
        eventually(true) { phone.host.activePeer != null }
        assertFalse(seen.any { it.startsWith("Ended") })
    }

    @Test
    fun `without permission nothing is touched`() {
        phone.hands.state = InputState.VIEW_ONLY
        connect()
        eventually(true) { "InputViewOnly" in seen }
        viewer.ask("button Left down 0 0")
        viewer.ask("tap PhoneHome")
        viewer.ask("type secreto")
        viewer.ask("show full")
        eventually(true) { phone.screen.log.isNotEmpty() } // Los mensajes se atienden en orden: ya leyó los de antes.
        phone.hands.state = InputState.READY
        eventually(true) { "InputReady" in seen }
        assertTrue(phone.hands.done.isEmpty() && phone.hands.strokes.isEmpty())

        phone.hands.isRefusing = true
        viewer.ask("button Left down 0 0")
        eventually(true) { "InputRefused" in seen }
    }

    @Test
    fun `the finger is lifted when the viewer goes away`() {
        connect()
        viewer.ask("button Left down 0.5 0.5")
        eventually(1) { phone.hands.strokes.size }
        viewer.ask("close")
        eventually(true) { phone.hands.strokes.last().isLast }
    }

    @Test
    fun `without a notice nobody enters`() {
        pair()
        phone.notice.isAllowed = false
        assertEquals("NoNotice", viewer.ask("connect"))
        eventually(null) { phone.host.activePeer }
        phone.notice.isAllowed = true
        assertEquals("Móvil de prueba ñ", viewer.ask("connect"))
    }

    @Test
    fun `forgetting the viewer ends its connection and keeps it out`() {
        connect()
        phone.host.revoke(PeerId.parse(viewer.id)!!)
        eventually(true) { "EndedNotPaired" in seen }
        assertEquals("NotPaired", viewer.ask("connect"))
        assertEquals("NotPaired", viewer.ask("connect"))
    }

    @Test
    fun `stopping sharing ends the connection`() {
        connect()
        phone.host.close()
        eventually(true) { "EndedClosed" in seen }
        assertEquals("Unreachable", viewer.ask("connect"))
    }

    @Test
    fun `the code is hidden as soon as someone can see the screen`() {
        pair()
        phone.pairing.open()
        viewer.ask("connect")
        eventually(null) { phone.pairing.current }
    }

    @Test
    fun `a phone does not take the clipboard`() {
        connect()
        viewer.ask("clipboard")
        eventually(true) { "EndedProtocol" in seen || "EndedClosed" in seen }
        assertEquals("Móvil de prueba ñ", viewer.ask("connect"), "Puede volver a entrar.")
    }

    private fun pair() {
        phone.pairing.open()
        val answer = viewer.ask("pair ${phone.address} ${phone.pairing.current!!.code}")
        assertEquals("${phone.identity.id} Móvil de prueba ñ", answer)
    }

    private fun connect() {
        pair()
        assertEquals("Móvil de prueba ñ", viewer.ask("connect"))
    }

    private fun hash(data: ByteArray) =
        MessageDigest.getInstance("SHA-256").digest(data).take(4).joinToString("") { "%02X".format(it) }
}
