package remotedevices.pc.keyboard

import org.junit.jupiter.api.AfterEach
import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertFalse
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Test
import remotedevices.link.messages.HeldKeys
import remotedevices.link.messages.RemoteKey
import remotedevices.pc.SentInput

class RemoteTextTest {
    private val sent = SentInput()
    private val modifiers = ModifierKeys()
    private var restarts = 0
    private val text = RemoteText(sent.input, modifiers) { restarts++ }

    @AfterEach
    fun close() = sent.input.close()

    @Test
    fun `writes as the word grows`() {
        for (step in listOf("a", "añ", "año")) text.compose(step)
        text.commit("año ")
        text.commit("😀")
        assertEquals("«a» «ñ» «o» « » «😀»", sent.take())
    }

    @Test
    fun `a correction erases only what changed`() {
        text.compose("camino")
        text.commit("camión")
        assertEquals("«camino» $BACK $BACK «ón»", sent.take().replace("$BACK $BACK $BACK", "MAL"))
        text.compose("")
        assertEquals("", sent.take())
    }

    @Test
    fun `an accent put on afterwards replaces the letter`() {
        text.compose("e")
        text.compose("e\u0301")
        assertEquals("«e» $BACK «é»", sent.take())
        text.commit("é")
        assertEquals("", sent.take())
    }

    @Test
    fun `an emoji is never cut in half`() {
        text.compose("😀")
        text.compose("😁")
        assertEquals("«😀» $BACK «😁»", sent.take())
    }

    @Test
    fun `a line break is Enter`() {
        text.commit("uno\ndos")
        assertEquals("«uno» +ENTER -ENTER «dos»", sent.take())
    }

    @Test
    fun `erases around`() {
        text.compose("ab")
        text.delete(1, 1)
        text.compose("c")
        assertEquals("«ab» $BACK +DELETE -DELETE «c»", sent.take())
        text.delete(-5, 1_000_000)
        assertEquals(200, sent.take().split(' ').count { it == "+DELETE" })
    }

    @Test
    fun `with Ctrl a letter is an order`() {
        modifiers.touch(HeldKeys.CONTROL)
        text.compose("C")
        assertEquals("Ctrl·+c Ctrl·-c release", sent.take())
        assertEquals(1, restarts)
        text.compose("v")
        assertEquals("«v»", sent.take())
    }

    @Test
    fun `a locked key stays for all`() {
        modifiers.touch(HeldKeys.ALT)
        modifiers.touch(HeldKeys.ALT)
        assertTrue(modifiers.isLocked(HeldKeys.ALT))
        text.press(RemoteKey.TAB)
        text.press(RemoteKey.TAB)
        assertEquals(List(2) { "Alt·+TAB Alt·-TAB release" }.joinToString(" "), sent.take())
        modifiers.touch(HeldKeys.ALT)
        assertFalse(modifiers.isLocked(HeldKeys.ALT))
        assertEquals(HeldKeys.NONE, modifiers.held)
    }

    @Test
    fun `shift writes a capital`() {
        modifiers.touch(HeldKeys.SHIFT)
        text.compose("ñ")
        text.compose("ña")
        assertEquals("«Ñ» «a»", sent.take())
        modifiers.touch(HeldKeys.SHIFT)
        text.press(RemoteKey.LEFT)
        assertEquals("Shift·+LEFT Shift·-LEFT release", sent.take())
    }

    private companion object {
        const val BACK = "+BACKSPACE -BACKSPACE"
    }
}
