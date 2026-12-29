package remotedevices.link

import org.junit.jupiter.api.Assertions.assertArrayEquals
import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Test
import remotedevices.link.messages.MessageType
import remotedevices.link.messages.PayloadWriter
import remotedevices.link.messages.Refused
import remotedevices.link.messages.Slice
import remotedevices.link.transport.LinkSession
import remotedevices.link.transport.SendPriority
import java.util.concurrent.CopyOnWriteArrayList
import java.util.concurrent.LinkedBlockingQueue

class TransportTest {
    @Test
    fun `each side knows who the other is`() = LinkPair.open().use {
        assertEquals(LinkPair.agentIdentity.id, it.viewer.peer)
        assertEquals(LinkPair.viewerIdentity.id, it.agent.peer)
        assertArrayEquals(it.viewer.channel.binding, it.agent.channel.binding)
        assertEquals(32, it.agent.channel.binding.size)
    }

    @Test
    fun `messages arrive whole whatever their size`() = LinkPair.open().use { pair ->
        pair.agent.limit = 1_000_000
        for (size in listOf(0, 1, 1019, 1024, 1025, 16_384, 300_000)) {
            val big = ByteArray(size) { it.toByte() }
            val sent = LinkPair.background { pair.viewer.write(36, byteArrayOf(9), Slice(byteArrayOf(7) + big, 1, size)) }
            val got = pair.agent.read()
            sent.result()
            assertEquals(36, got.type)
            assertArrayEquals(byteArrayOf(9) + big, got.payload)
        }
    }

    @Test
    fun `a stranger cannot ask for memory`() = LinkPair.open().use { pair ->
        pair.viewer.write(MessageType.HELLO, ByteArray(4097))
        assertEquals(LinkProblem.PROTOCOL, problemOf { pair.agent.read() })
    }

    @Test
    fun `a refusal says why`() = LinkPair.open().use { pair ->
        pair.agent.write(MessageType.REFUSED, Refused(LinkProblem.BUSY).write())
        assertEquals(LinkProblem.BUSY, problemOf { pair.viewer.expect(MessageType.WELCOME) })
    }

    @Test
    fun `measures the round trip and closes saying why`() = LinkPair.open().use { pair ->
        val agent = LinkSession(pair.agent)
        val viewer = LinkSession(pair.viewer)
        val ended = agent.endedReason()
        agent.start {}
        viewer.start {}
        while (viewer.roundTrip < 0) Thread.sleep(5)
        assertTrue(kotlin.math.abs(viewer.clockOffset) < 1_000_000, "Los dos usan el mismo reloj.")
        viewer.close(LinkProblem.BUSY)
        assertEquals(LinkProblem.BUSY, ended.result().problem)
        assertEquals(LinkProblem.BUSY, viewer.endedReason().result().problem)
        assertEquals(LinkProblem.BUSY, problemOf { viewer.send(36, ByteArray(0), Slice.EMPTY, SendPriority.SCREEN) })
    }

    @Test
    fun `a silent peer is given up`() = LinkPair.open().use { pair ->
        val viewer = LinkSession(pair.viewer, silenceLimit = 300)
        viewer.start {}
        assertEquals(LinkProblem.CLOSED, viewer.endedReason().result().problem)
    }

    @Test
    fun `a failure while handling a message closes only the connection`() = LinkPair.open().use { pair ->
        val agent = LinkSession(pair.agent)
        val viewer = LinkSession(pair.viewer)
        agent.start { error("prueba") }
        viewer.start {}
        viewer.post(MessageType.SCREEN_STOP)
        assertEquals(LinkProblem.PROTOCOL, agent.endedReason().result().problem)
        assertEquals(LinkProblem.CLOSED, viewer.endedReason().result().problem)
    }

    @Test
    fun `control goes ahead of what is waiting`() = LinkPair.open().use { pair ->
        val agent = LinkSession(pair.agent)
        val viewer = LinkSession(pair.viewer)
        val order = LinkedBlockingQueue<Int>()
        viewer.start { order += it.type }
        val frames = List(3) {
            LinkPair.background { agent.send(MessageType.SCREEN_FRAME, ByteArray(0), Slice.of(ByteArray(100)), SendPriority.SCREEN) }
        }
        Thread.sleep(50)
        agent.post(MessageType.INPUT_STATE, byteArrayOf(1))
        agent.start {}
        frames.forEach { it.result() }
        assertEquals(MessageType.INPUT_STATE, order.take())
        agent.close()
        viewer.close()
    }

    @Test
    fun `a pong nobody asked for ends the session`() = LinkPair.open().use { pair ->
        val viewer = LinkSession(pair.viewer)
        viewer.start {}
        pair.agent.limit = 1000
        pair.agent.write(MessageType.PONG, PayloadWriter().i64(Long.MAX_VALUE).i64(0).written)
        assertEquals(LinkProblem.PROTOCOL, viewer.endedReason().result().problem)
    }

    @Test
    fun `listeners hear the end once`() = LinkPair.open().use { pair ->
        val viewer = LinkSession(pair.viewer)
        val heard = CopyOnWriteArrayList<LinkProblem>()
        viewer.onEnded { heard += it.problem }
        viewer.start {}
        viewer.close()
        viewer.close(LinkProblem.BUSY)
        pair.agent.close()
        Thread.sleep(50)
        assertEquals(listOf(LinkProblem.CLOSED), heard.toList())
    }
}
