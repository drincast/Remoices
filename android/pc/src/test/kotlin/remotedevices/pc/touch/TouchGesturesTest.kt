package remotedevices.pc.touch

import org.junit.jupiter.api.AfterEach
import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Test
import remotedevices.link.messages.HeldKeys
import remotedevices.pc.SentInput
import remotedevices.pc.keyboard.ModifierKeys
import kotlin.random.Random

/** La vista mide 1000x1000 y la pantalla del PC también: una parte de 100 son 10 píxeles. */
class TouchGesturesTest {
    private val sent = SentInput()
    private val viewport = Viewport().apply {
        setView(1000, 1000)
        setPicture(1000, 1000)
    }
    private val modifiers = ModifierKeys()
    private val fingers = mutableMapOf<Int, Finger>()
    private var now = 1000L
    private var held: Pair<Long, () -> Unit>? = null
    private var felt = 0
    private val gestures = TouchGestures(
        sent.input,
        viewport,
        modifiers,
        pixels = 1.0,
        later = { wait, action ->
            held = now + wait to action
            { held = null }
        },
        feel = { felt++ },
        viewChanged = {},
    )

    @AfterEach
    fun close() = sent.input.close()

    @Test
    fun `a tap is a click`() {
        tap(100, 200)
        assertEquals("+LEFT(10,20) -LEFT(10,20)", sent.take())
    }

    @Test
    fun `two taps land on the same spot`() {
        tap(100, 200)
        pass(100)
        tap(120, 210)
        assertEquals("+LEFT(10,20) -LEFT(10,20) +LEFT(10,20) -LEFT(10,20)", sent.take())
        pass(1000)
        tap(120, 210)
        assertEquals("+LEFT(12,21) -LEFT(12,21)", sent.take())
        pass(100)
        tap(400, 400)
        assertEquals("+LEFT(40,40) -LEFT(40,40)", sent.take())
    }

    @Test
    fun `a still finger is the right button`() {
        down(1, 300, 300)
        pass(500)
        assertEquals(1, felt)
        move(1, 303, 303)
        assertEquals("", sent.take())
        up(1)
        assertEquals("+RIGHT(30,30) -RIGHT(30,30)", sent.take())
    }

    @Test
    fun `a still finger that then moves drags`() {
        down(1, 300, 300)
        pass(500)
        move(1, 500, 300)
        assertEquals("+LEFT(30,30) move(50,30)", sent.take())
        down(2, 900, 900)
        Thread.sleep(20) // más rápido, el movimiento esperaría su turno
        move(1, 600, 300)
        assertEquals("move(60,30)", sent.take())
        up(2)
        up(1)
        assertEquals("-LEFT(60,30)", sent.take())
    }

    @Test
    fun `losing the touch releases the button`() {
        down(1, 300, 300)
        pass(500)
        move(1, 500, 300)
        sent.take()
        gestures.cancel()
        fingers.clear()
        assertEquals("-LEFT(50,30)", sent.take())
        tap(100, 100)
        assertEquals("+LEFT(10,10) -LEFT(10,10)", sent.take())
    }

    @Test
    fun `a finger moves the pointer, and the picture when it is close`() {
        down(1, 300, 300)
        move(1, 400, 500)
        up(1)
        assertEquals("move(40,50)", sent.take())

        viewport.zoomBy(2.0, 500.0, 500.0)
        val before = viewport.left
        down(1, 300, 300)
        move(1, 400, 300)
        up(1)
        assertEquals("", sent.take())
        assertEquals(before + 100, viewport.left, 1e-6)
        tap(500, 500)
        assertEquals("+LEFT(45,50) -LEFT(45,50)", sent.take())
    }

    @Test
    fun `two fingers together turn the wheel`() {
        down(1, 400, 400)
        down(2, 600, 400)
        move(1 to (400 to 440), 2 to (600 to 440))
        move(1 to (400 to 420), 2 to (600 to 420))
        move(1 to (440 to 420), 2 to (640 to 420))
        up(1)
        move(2, 900, 900)
        up(2)
        assertEquals("wheel[0,120](50,40) wheel[0,-60](50,40) wheel[-120,0](50,40)", sent.take())
    }

    @Test
    fun `two fingers apart zoom`() {
        down(1, 450, 500)
        down(2, 550, 500)
        move(1 to (400 to 500), 2 to (600 to 500))
        assertEquals(2.0, viewport.zoom, 1e-6)
        assertEquals(0.5, viewport.locate(500.0, 500.0).x, 1e-6)
        up(2)
        move(1, 0, 0)
        assertEquals(0.5, viewport.locate(500.0, 500.0).x, 1e-6)

        down(2, 200, 0)
        move(1 to (0 to 0), 2 to (100 to 0))
        assertEquals(1.0, viewport.zoom, 1e-6, "El dedo que quedó sirve para seguir.")
        up(1)
        up(2)
        assertEquals("", sent.take())
    }

    @Test
    fun `taps with more fingers are the other buttons`() {
        down(1, 400, 400)
        down(2, 600, 400)
        up(1)
        move(2, 601, 400)
        up(2)
        assertEquals("+RIGHT(50,40) -RIGHT(50,40)", sent.take())
        for ((id, x) in listOf(1 to 400, 2 to 500, 3 to 600)) down(id, x, 400)
        for (id in 1..3) up(id)
        assertEquals("+MIDDLE(50,40) -MIDDLE(50,40)", sent.take())
        down(1, 400, 400)
        down(2, 600, 400)
        pass(800)
        up(1)
        up(2)
        assertEquals("", sent.take(), "Dos dedos quietos mucho rato no son un toque.")
        assertEquals(0, felt)
    }

    @Test
    fun `outside the picture nothing is clicked`() {
        viewport.setPicture(1000, 500)
        tap(500, 100)
        assertEquals("", sent.take())
        tap(500, 240)
        assertEquals("+LEFT(50,0) -LEFT(50,0)", sent.take(), "Cerca del borde sí.")
    }

    @Test
    fun `held keys go with one click`() {
        modifiers.touch(HeldKeys.CONTROL)
        tap(100, 100)
        pass(1000)
        tap(100, 100)
        assertEquals("Ctrl·+LEFT(10,10) Ctrl·-LEFT(10,10) +LEFT(10,10) -LEFT(10,10)", sent.take())
    }

    /** Pase lo que pase con los dedos, al levantarlos no queda ningún botón apretado. */
    @Test
    fun `nothing stays pressed`() {
        val random = Random(11)
        repeat(3000) {
            repeat(random.nextInt(1, 15)) {
                val id = random.nextInt(4)
                val x = random.nextInt(1000)
                val y = random.nextInt(1000)
                when {
                    id !in fingers -> down(id, x, y)
                    random.nextInt(3) == 0 -> up(id)
                    random.nextInt(4) == 0 -> pass(random.nextLong(600))
                    else -> move(id, x, y)
                }
            }
            fingers.keys.toList().forEach(::up)
            val pressed = mutableListOf<Char>()
            for (event in sent.take().split(' ')) if (event.contains("LEFT") || event.contains("RIGHT") || event.contains("MIDDLE")) {
                assertEquals(if (pressed.isEmpty()) '+' else '-', event[0])
                if (pressed.isEmpty()) pressed += event[0] else pressed.clear()
            }
            assertTrue(pressed.isEmpty())
        }
    }

    private fun tap(x: Int, y: Int) {
        down(1, x, y)
        pass(50)
        up(1)
    }

    private fun down(id: Int, x: Int, y: Int) {
        val finger = Finger(id, x.toDouble(), y.toDouble())
        fingers[id] = finger
        gestures.down(finger, now)
    }

    private fun move(id: Int, x: Int, y: Int) = move(id to (x to y))

    private fun move(vararg moved: Pair<Int, Pair<Int, Int>>) {
        for ((id, place) in moved) fingers[id] = Finger(id, place.first.toDouble(), place.second.toDouble())
        gestures.move(fingers.values.toList())
    }

    private fun up(id: Int) {
        fingers.remove(id)
        gestures.up(id, now)
    }

    private fun pass(milliseconds: Long) {
        now += milliseconds
        held?.takeIf { it.first <= now }?.let {
            held = null
            it.second()
        }
    }
}
