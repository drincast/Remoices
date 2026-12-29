package remoices.link

import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.DynamicTest
import org.junit.jupiter.api.DynamicTest.dynamicTest
import org.junit.jupiter.api.Test
import org.junit.jupiter.api.TestFactory
import remoices.link.messages.CursorPosition
import remoices.link.messages.CursorShape
import remoices.link.messages.DeviceKind
import remoices.link.messages.Hello
import remoices.link.messages.InputState
import remoices.link.messages.KeyChange
import remoices.link.messages.Message
import remoices.link.messages.PayloadWriter
import remoices.link.messages.PointerButtonChange
import remoices.link.messages.PointerMove
import remoices.link.messages.PointerPlace
import remoices.link.messages.PointerWheel
import remoices.link.messages.Refused
import remoices.link.messages.ScreenFrame
import remoices.link.messages.ScreenFrameShown
import remoices.link.messages.ScreenList
import remoices.link.messages.ScreenState
import remoices.link.messages.StartScreen
import remoices.link.messages.TypedText
import remoices.link.messages.Welcome
import kotlin.random.Random

/** Lo que llega de fuera se rechaza entero si no tiene la forma acordada, y nunca hace otra cosa. */
class MalformedMessageTest {
    private val readers = mapOf<String, (Message) -> Any>(
        "Hello" to Hello::read,
        "Welcome" to Welcome::read,
        "Refused" to Refused::read,
        "DeviceKind" to DeviceKind::read,
        "ScreenList" to ScreenList::read,
        "StartScreen" to StartScreen::read,
        "ScreenState" to ScreenState::read,
        "ScreenFrame" to ScreenFrame::read,
        "ScreenFrameShown" to ScreenFrameShown::read,
        "CursorShape" to CursorShape::read,
        "CursorPosition" to CursorPosition::read,
        "PointerMove" to PointerMove::read,
        "PointerButton" to PointerButtonChange::read,
        "PointerWheel" to PointerWheel::read,
        "KeyChange" to KeyChange::read,
        "TypedText" to TypedText::read,
        "InputState" to InputState::read,
    )

    private val place get() = PayloadWriter().text("a").u16(0).u16(0)

    @TestFactory
    fun `rejects what makes no sense`(): List<DynamicTest> = listOf(
        "ScreenList" to "too many" to PayloadWriter().i32(Int.MAX_VALUE).written,
        "ScreenList" to "one that is missing" to PayloadWriter().i32(1).written,
        "ScreenList" to "negative count" to PayloadWriter().i32(-1).written,
        "StartScreen" to "something left over" to StartScreen("a", false, 30).write() + 0,
        "StartScreen" to "no frames" to StartScreen("a", false, 0).write(),
        "StartScreen" to "too many frames" to StartScreen("a", false, 1000).write(),
        "StartScreen" to "long name" to StartScreen("a".repeat(300), false, 30).write(),
        "ScreenState" to "zero" to byteArrayOf(0),
        "ScreenState" to "unknown" to byteArrayOf(-56),
        "ScreenFrame" to "no video" to PayloadWriter().flag(true).i32(640).i32(480).i64(1).written,
        "ScreenFrame" to "huge" to PayloadWriter().flag(true).i32(Int.MAX_VALUE).i32(480).i64(1).byte(1).written,
        "ScreenFrame" to "flag that is not one" to PayloadWriter().byte(2).i32(640).i32(480).i64(1).byte(1).written,
        "ScreenFrameShown" to "short" to byteArrayOf(1, 2, 3),
        "CursorShape" to "missing pixels" to PayloadWriter().i32(256).i32(256).i32(0).i32(0).raw(ByteArray(16)).written,
        "CursorShape" to "point outside" to PayloadWriter().i32(2).i32(2).i32(2).i32(0).raw(ByteArray(16)).written,
        "CursorPosition" to "no screen" to PayloadWriter().flag(true).i32(1).i32(1).i32(0).i32(0).written,
        "PointerMove" to "unknown held key" to place.byte(16).written,
        "PointerButton" to "unknown button" to place.byte(9).flag(true).byte(0).written,
        "PointerWheel" to "too much" to PointerWheel(PointerPlace("a", 0, 0), 0, 6001, 0).write(),
        "KeyChange" to "unknown key" to PayloadWriter().byte(99).u16(0).flag(true).byte(0).written,
        "KeyChange" to "sign on another key" to PayloadWriter().byte(1).u16(65).flag(true).byte(0).written,
        "KeyChange" to "control sign" to PayloadWriter().byte(0).u16(10).flag(true).byte(0).written,
        "KeyChange" to "half a sign" to PayloadWriter().byte(0).u16(0xD800).flag(true).byte(0).written,
        "TypedText" to "line break" to TypedText("a\nb").write(),
        "TypedText" to "broken utf8" to PayloadWriter().bytes(byteArrayOf(0xC3.toByte())).written,
        "TypedText" to "too long" to TypedText("a".repeat(1025)).write(),
        "InputState" to "unknown" to byteArrayOf(9),
        "Refused" to "unknown" to byteArrayOf(10),
        "DeviceKind" to "unknown" to byteArrayOf(2),
        "Welcome" to "length that lies" to PayloadWriter().i32(200).byte(1).written,
    ).map { (what, payload) ->
        dynamicTest("${what.first}: ${what.second}") {
            assertEquals(LinkProblem.PROTOCOL, problemOf { val _ = readers.getValue(what.first)(Message(0, payload)) })
        }
    }

    @Test
    fun `another version is told apart from garbage`() {
        val other = PayloadWriter().u16(Hello.PROTOCOL_VERSION + 1).byte(99).written
        val same = PayloadWriter().u16(Hello.PROTOCOL_VERSION).byte(99).written
        assertEquals(LinkProblem.VERSION, problemOf { Hello.read(Message(0, other)) })
        assertEquals(LinkProblem.PROTOCOL, problemOf { Hello.read(Message(0, same)) })
    }

    @Test
    fun `garbage never does anything but fail as agreed`() {
        val random = Random(7)
        repeat(20_000) {
            val payload = random.nextBytes(random.nextInt(40))
            readers.values.forEach { read ->
                try {
                    val _ = read(Message(0, payload))
                } catch (_: LinkException) {
                    // Es lo acordado. Cualquier otra cosa hace fallar la prueba.
                }
            }
        }
    }

    @Test
    fun `what is typed does not slip into text`() {
        assertEquals("TypedText", TypedText("secreto").toString())
        assertEquals("KeyChange", KeyChange.read(Message(0, PayloadWriter().byte(0).u16(65).flag(true).byte(0).written)).toString())
    }
}
