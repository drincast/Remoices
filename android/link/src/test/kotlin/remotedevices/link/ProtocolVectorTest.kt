package remotedevices.link

import org.junit.jupiter.api.Assertions.assertArrayEquals
import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Test
import remotedevices.link.identity.Hex
import remotedevices.link.identity.MachineIdentity
import remotedevices.link.messages.CursorPosition
import remotedevices.link.messages.CursorShape
import remotedevices.link.messages.DeviceKind
import remotedevices.link.messages.HeldKeys
import remotedevices.link.messages.Hello
import remotedevices.link.messages.HelloIntent
import remotedevices.link.messages.InputState
import remotedevices.link.messages.KeyChange
import remotedevices.link.messages.Message
import remotedevices.link.messages.PointerButton
import remotedevices.link.messages.PointerButtonChange
import remotedevices.link.messages.PointerMove
import remotedevices.link.messages.PointerPlace
import remotedevices.link.messages.PointerWheel
import remotedevices.link.messages.Refused
import remotedevices.link.messages.RemoteKey
import remotedevices.link.messages.ScreenFrame
import remotedevices.link.messages.ScreenFrameShown
import remotedevices.link.messages.ScreenInfo
import remotedevices.link.messages.ScreenList
import remotedevices.link.messages.ScreenState
import remotedevices.link.messages.Slice
import remotedevices.link.messages.StartScreen
import remotedevices.link.messages.TypedText
import remotedevices.link.messages.Welcome
import remotedevices.testing.sharedTests
import java.io.File

/** Compara con lo que escribe el código en C#, byte a byte. Lo comprueba también ProtocolVectorTests, allí. */
class ProtocolVectorTest {
    private val vectors = File(sharedTests, "protocol/vectors.txt").readLines().associate {
        it.substringBefore(' ') to it.substringAfter(' ').chunked(2).map { byte -> byte.toInt(16).toByte() }.toByteArray()
    }
    private val used = mutableSetOf<String>()

    @Test
    fun `both languages write the same`() {
        val identity = MachineIdentity.fromSecret(ByteArray(32) { (it + 1).toByte() })
        same("Identity.Id", identity.id.value.chunked(2).map { it.toInt(16).toByte() }.toByteArray())
        same("Identity.Certificate", identity.certificate)

        both("Hello", Hello(HelloIntent.PAIR, "Móvil de Ñandú"), Hello::write, Hello::read)
        both("Welcome", Welcome("PC 1"), Welcome::write, Welcome::read)
        for (problem in LinkProblem.entries) both("Refused.${problem.ordinal}", Refused(problem), Refused::write, Refused::read)

        both("DeviceKind", DeviceKind.PHONE, DeviceKind::write, DeviceKind::read)
        val screens = ScreenList(listOf(ScreenInfo("a", "Pantalla ñ", 1920, 1080, true), ScreenInfo("b", "", 0, 0, false)))
        both("ScreenList", screens, ScreenList::write, ScreenList::read)
        both("StartScreen", StartScreen("a", true, 60), StartScreen::write, StartScreen::read)
        for (state in ScreenState.entries) both("ScreenState.${state.code}", state, ScreenState::write, ScreenState::read)
        same("ScreenFrame.Header", ScreenFrame(true, 1280, 720, 0x0102030405060708, Slice.EMPTY).writeHeader())
        both("ScreenFrameShown", ScreenFrameShown(-2), ScreenFrameShown::write, ScreenFrameShown::read)

        val shape = CursorShape.read(message("CursorShape"))
        assertEquals(listOf(1, 2, 0, 1), listOf(shape.width, shape.height, shape.hotX, shape.hotY))
        assertArrayEquals(byteArrayOf(1, 2, 3, 4, 5, 6, 7, 8), shape.pixels.toByteArray())
        assertEquals(CursorPosition(true, -3, 700, 1920, 1080), CursorPosition.read(message("CursorPosition")))

        val place = PointerPlace("a", 0, 65_535)
        both("PointerMove", PointerMove(place, HeldKeys.SHIFT or HeldKeys.META), PointerMove::write, PointerMove::read)
        both("PointerButton", PointerButtonChange(place, PointerButton.RIGHT, true, 0), PointerButtonChange::write, PointerButtonChange::read)
        both("PointerWheel", PointerWheel(place, -30, 240, HeldKeys.CONTROL), PointerWheel::write, PointerWheel::read)
        both("Text", TypedText("¿Qué año? 😀"), TypedText::write, TypedText::read)
        both("Key.Character", KeyChange(RemoteKey.CHARACTER, 'ñ', true, HeldKeys.CONTROL), KeyChange::write, KeyChange::read)
        for (key in RemoteKey.entries - RemoteKey.CHARACTER) {
            both("Key.${key.code}", KeyChange(key, '\u0000', false, HeldKeys.ALL), KeyChange::write, KeyChange::read)
        }
        for (state in InputState.entries) both("InputState.${state.code}", state, InputState::write, InputState::read)

        assertEquals(vectors.keys, used, "Hay algo que solo conoce uno de los dos lenguajes.")
    }

    private fun message(name: String): Message {
        used += name
        return Message(0, vectors.getValue(name))
    }

    private fun same(name: String, written: ByteArray) =
        assertEquals(Hex.encode(message(name).payload), Hex.encode(written), name)

    private fun <T> both(name: String, value: T, write: (T) -> ByteArray, read: (Message) -> T) {
        same(name, write(value))
        assertEquals(value, read(message(name)), name)
    }
}
