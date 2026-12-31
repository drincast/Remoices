package remoices.pc

import org.junit.jupiter.api.AfterEach
import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Test
import remoices.link.messages.Message
import remoices.link.messages.MessageType
import remoices.link.messages.PointerButton
import remoices.link.messages.PointerMove
import remoices.link.messages.PointerWheel
import remoices.link.messages.RemoteKey
import remoices.link.messages.TypedText
import remoices.testing.eventually
import java.util.concurrent.CopyOnWriteArrayList

class PcInputTest {
    private val sent = CopyOnWriteArrayList<Message>()
    private val input = PcInput({ type, payload -> sent += Message(type, payload) }, { "a" })

    @AfterEach
    fun close() = input.close()

    @Test
    fun `a storm of moves is thinned and the last one always arrives`() {
        val start = System.nanoTime()
        repeat(1000) { input.move(it / 999.0, 0.0) }
        eventually(65_535) { PointerMove.read(sent.last()).place.x }
        val most = (System.nanoTime() - start) / 8_000_000 + 2 // uno cada 8 ms, tarde lo que tarde este equipo
        assertTrue(sent.size <= most, "${sent.size} de $most")
    }

    @Test
    fun `a click drops the move that was waiting`() {
        input.move(0.1, 0.1)
        input.move(0.2, 0.2)
        input.press(PointerButton.LEFT, true, 0.3, 0.3)
        Thread.sleep(30)
        // En un equipo ocupado el segundo pudo salir ya, a su hora. Lo que no puede es llegar después del botón.
        assertEquals(MessageType.POINTER_BUTTON, sent.last().type)
    }

    @Test
    fun `a key waits for the move before it`() {
        input.move(0.1, 0.1)
        input.move(0.2, 0.2)
        input.press(RemoteKey.DELETE, true)
        assertEquals(listOf(MessageType.POINTER_MOVE, MessageType.POINTER_MOVE, MessageType.KEY), sent.map { it.type })
    }

    @Test
    fun `long text goes in pieces and no sign is broken`() {
        val text = "a" + "😀".repeat(400) + "ñ\n\t\u0085" + "z".repeat(300)
        input.type(text)
        assertEquals(text.replace(Regex("[\n\t\u0085]"), ""), sent.joinToString("") { TypedText.read(it).text })
        assertTrue(sent.size > 1)
        sent.clear()
        input.type("\n")
        assertEquals(0, sent.size)
    }

    @Test
    fun `places and turns stay within what is allowed`() {
        input.move(-3.0, 7.0)
        assertEquals(0 to 65_535, PointerMove.read(sent.last()).place.let { it.x to it.y })
        input.turn(1000.0, -0.25, 0.0, 0.0)
        assertEquals(PointerWheel.MAXIMUM to -30, PointerWheel.read(sent.last()).let { it.right to it.up })
    }
}
