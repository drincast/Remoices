package remotedevices.phone.input

import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Test
import remotedevices.link.messages.PointerPlace

class FingerTest {
    private val screen = SlowScreen()
    private var now = 1_000L
    private var refusals = 0
    private val finger = Finger(screen, { now }) { refusals++ }

    private val a = Spot(100, 100)
    private val b = Spot(200, 100)
    private val c = Spot(300, 100)

    @Test
    fun `a click is one touch`() {
        finger.down(a)
        now += 80
        finger.up(a)
        screen.finish()
        assertEquals(
            listOf(Stroke(listOf(a), 0, 10, isFirst = true, isLast = false), Stroke(listOf(a), 0, 10, isFirst = false, isLast = true)),
            screen.strokes,
        )
    }

    @Test
    fun `a finger held down stays down until released`() {
        finger.down(a)
        screen.finish()
        now += 5_000
        assertEquals(1, screen.strokes.size)
        finger.up(a)
        assertEquals(Stroke(listOf(a), 0, 10, isFirst = false, isLast = true), screen.strokes.last())
    }

    @Test
    fun `a drag goes on from where the last piece ended`() {
        finger.down(a)
        now += 20
        finger.move(b)
        now += 20
        finger.move(c)
        assertEquals(1, screen.strokes.size, "Mientras se dibuja un trozo, lo demás espera.")
        screen.finish()
        assertEquals(Stroke(listOf(a, b, c), 0, 40, isFirst = false, isLast = false), screen.strokes.last())
        finger.up(c)
        screen.finish()
        assertEquals(Stroke(listOf(c), 0, 10, isFirst = false, isLast = true), screen.strokes.last())
    }

    @Test
    fun `a pause inside a drag is kept`() {
        finger.down(a)
        now += 20
        finger.move(b)
        now += 300
        finger.move(b)
        screen.finish()
        assertEquals(listOf(a, b), screen.strokes.last().spots)
        assertEquals(20, screen.strokes.last().duration)
    }

    @Test
    fun `two quick clicks are far enough apart to count as two`() {
        finger.down(a)
        finger.up(a)
        finger.down(a)
        finger.up(a)
        while (screen.isBusy) screen.finish()
        assertEquals(listOf(true, false, true), screen.strokes.map(Stroke::isFirst))
        assertEquals(60, screen.strokes[2].delay, "10 ms de dibujo y 50 de separación.")
        assertEquals(listOf(false, true, true), screen.strokes.map(Stroke::isLast))
    }

    @Test
    fun `a real touch ends the drag and not the next one`() {
        finger.down(a)
        finger.move(b)
        screen.finish(isComplete = false)
        finger.move(c)
        finger.up(c)
        assertEquals(1, screen.strokes.size)
        finger.down(b)
        assertEquals(Stroke(listOf(b), 0, 10, isFirst = true, isLast = false), screen.strokes.last())
    }

    @Test
    fun `what the system refuses is told and forgotten`() {
        screen.isRefusing = true
        finger.down(a)
        assertEquals(1, refusals)
        screen.isRefusing = false
        finger.move(b)
        finger.up(b)
        finger.lift()
        assertEquals(emptyList<Stroke>(), screen.strokes)
        finger.down(a)
        assertEquals(1, screen.strokes.size)
    }

    @Test
    fun `letting go lifts the finger where it is`() {
        finger.lift()
        finger.down(a)
        finger.move(b)
        finger.lift()
        finger.lift()
        while (screen.isBusy) screen.finish()
        assertEquals(b, screen.strokes.last().spots.last())
        assertTrue(screen.strokes.last().isLast)
        assertEquals(1, screen.strokes.count(Stroke::isLast))
    }

    @Test
    fun `the wheel moves the finger the other way and stops before lifting it`() {
        val middle = Spot(PointerPlace.MAXIMUM / 2, PointerPlace.MAXIMUM / 2)
        finger.turn(middle, right = 0, down = 8_000)
        now += 100
        screen.finish()
        while (screen.isBusy) screen.finish()
        val (slide, hold) = screen.strokes
        assertEquals(listOf(middle, Spot(middle.x, middle.y - 8_000)), slide.spots)
        assertEquals(90, slide.duration)
        assertEquals(Stroke(listOf(slide.spots.last()), 0, 50, isFirst = false, isLast = true), hold)
    }

    @Test
    fun `turning fast makes fewer and longer slides, away from the edges`() {
        val corner = Spot(0, PointerPlace.MAXIMUM)
        repeat(1_000) { finger.turn(corner, right = 0, down = -8_000) }
        while (screen.isBusy) {
            now += 100
            screen.finish()
        }
        val slides = screen.strokes.filter(Stroke::isFirst)
        assertTrue(slides.size in 2..5, "${slides.size}")
        val margin = PointerPlace.MAXIMUM / 10
        val inside = margin..PointerPlace.MAXIMUM - margin
        assertTrue(slides.flatMap(Stroke::spots).all { it.x in inside && it.y in inside })
        assertTrue(slides.all { it.spots.last().y > it.spots.first().y }, "Hacia arriba, el dedo baja.")
    }

    @Test
    fun `a viewer that does not stop cannot fill the memory`() {
        repeat(5_000) {
            finger.down(a)
            finger.move(Spot(it, 0))
            finger.move(Spot(it, 1))
            finger.up(b)
        }
        var pieces = 0
        while (screen.isBusy) {
            screen.finish()
            pieces++
        }
        assertTrue(pieces < 300, "$pieces")
        assertTrue(screen.strokes.last().isLast)
        finger.down(c)
        assertEquals(listOf(c), screen.strokes.last().spots)
    }

    /** Una pantalla que termina cada trozo cuando se le dice. */
    private class SlowScreen : TouchScreen {
        val strokes = mutableListOf<Stroke>()
        var isRefusing = false
        private var done: ((Boolean) -> Unit)? = null

        val isBusy get() = done != null

        override fun draw(stroke: Stroke, done: (Boolean) -> Unit): Boolean {
            check(this.done == null) { "Un trozo a la vez." }
            if (isRefusing) return false
            strokes += stroke
            this.done = done
            return true
        }

        fun finish(isComplete: Boolean = true) {
            val finished = done!!
            done = null
            finished(isComplete)
        }
    }
}
