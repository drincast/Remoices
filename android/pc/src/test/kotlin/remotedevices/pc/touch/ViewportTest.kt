package remotedevices.pc.touch

import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertFalse
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Test
import kotlin.random.Random

class ViewportTest {
    private val viewport = Viewport()

    @Test
    fun `the whole screen fits and is centered`() {
        viewport.setView(1000, 2000)
        viewport.setPicture(1920, 1080)
        assertEquals(0.0, viewport.left, CLOSE)
        assertEquals((2000 - 562.5) / 2, viewport.top, CLOSE)
        near(Point(0.5, 0.5), viewport.locate(500.0, 1000.0))
        near(Point(1.0, 1.0), viewport.locate(1000.0, 1281.25))
    }

    @Test
    fun `zooming keeps what is under the fingers`() {
        viewport.setView(1600, 900)
        viewport.setPicture(1600, 900)
        val before = viewport.locate(1200.0, 300.0)
        viewport.zoomBy(2.0, 1200.0, 300.0)
        near(before, viewport.locate(1200.0, 300.0))
        assertEquals(2.0, viewport.zoom)
        viewport.zoomBy(0.01, 0.0, 0.0)
        assertEquals(1.0, viewport.zoom)
        assertEquals(0.0, viewport.left, CLOSE)
        viewport.zoomBy(1000.0, 0.0, 0.0)
        assertEquals(Viewport.MAXIMUM_ZOOM, viewport.zoom)
    }

    @Test
    fun `there is never a gap at an edge`() {
        val random = Random(3)
        viewport.setView(1080, 2200)
        viewport.setPicture(1920, 1080)
        repeat(5000) {
            when (random.nextInt(4)) {
                0 -> viewport.pan(random.nextDouble(-3000.0, 3000.0), random.nextDouble(-3000.0, 3000.0))
                1 -> viewport.zoomBy(random.nextDouble(0.3, 3.0), random.nextDouble(1080.0), random.nextDouble(2200.0))
                2 -> viewport.setView(random.nextInt(1, 3000), random.nextInt(1, 3000))
                else -> viewport.setPicture(random.nextInt(2, 4000), random.nextInt(2, 4000))
            }
            viewport.setView(1080, 2200)
            viewport.setPicture(1920, 1080)
            covers(viewport.left, 1920 * viewport.scale, 1080.0)
            covers(viewport.top, 1080 * viewport.scale, 2200.0)
        }
    }

    @Test
    fun `turning the phone keeps looking at the same place`() {
        viewport.setView(1000, 1000)
        viewport.setPicture(1000, 1000)
        viewport.zoomBy(4.0, 300.0, 300.0)
        val before = viewport.locate(500.0, 500.0)
        viewport.setView(1000, 600)
        near(before, viewport.locate(500.0, 300.0))
        viewport.setPicture(500, 500)
        near(before, viewport.locate(500.0, 300.0), "La misma pantalla con la mitad de detalle.")
        viewport.setPicture(1920, 1080)
        assertFalse(viewport.isZoomed, "Otra pantalla.")
    }

    @Test
    fun `knows what was touched`() {
        assertFalse(viewport.contains(0.0, 0.0, 10.0), "Todavía no hay imagen.")
        viewport.setView(1000, 2000)
        viewport.setPicture(1000, 1000)
        assertTrue(viewport.contains(5.0, 495.0, 10.0))
        assertFalse(viewport.contains(5.0, 480.0, 10.0))
    }

    private fun covers(start: Double, length: Double, view: Double) {
        if (length <= view + CLOSE) {
            assertEquals((view - length) / 2, start, CLOSE)
        } else {
            assertTrue(start <= CLOSE && start + length >= view - CLOSE, "$start $length $view")
        }
    }

    private fun near(expected: Point, actual: Point, why: String = "") {
        assertEquals(expected.x, actual.x, CLOSE, why)
        assertEquals(expected.y, actual.y, CLOSE, why)
    }

    private companion object {
        const val CLOSE = 1e-6
    }
}
