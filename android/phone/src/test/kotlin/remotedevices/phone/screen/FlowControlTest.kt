package remotedevices.phone.screen

import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertFalse
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Test

class FlowControlTest {
    private var now = 0L
    private val flow = FlowControl { now }

    @Test
    fun `waits while three pictures are on their way`() {
        for (id in 1L..3) {
            assertTrue(flow.await(0))
            flow.sent(id)
        }
        assertFalse(flow.await(1))
        assertTrue(flow.shown(1))
        assertTrue(flow.await(1))
    }

    @Test
    fun `a slow viewer gets lighter pictures and a quick one gets them back`() {
        repeat(10) { show(it.toLong(), 200) }
        assertEquals(39, flow.qp)
        repeat(10) { show(it.toLong(), 120) }
        assertEquals(39, flow.qp)
        repeat(10) { show(it.toLong(), 20) }
        assertEquals(37, flow.qp)
        flow.settle()
        assertEquals(24, flow.qp)
    }

    @Test
    fun `pictures are shown in the order they were sent`() {
        assertFalse(flow.shown(1))
        flow.sent(1)
        flow.sent(2)
        assertFalse(flow.shown(2))
    }

    private fun show(id: Long, delay: Long) {
        flow.sent(id)
        now += delay
        assertTrue(flow.shown(id))
    }
}
