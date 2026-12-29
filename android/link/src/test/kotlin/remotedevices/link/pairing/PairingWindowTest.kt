package remotedevices.link.pairing

import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertFalse
import org.junit.jupiter.api.Assertions.assertNotEquals
import org.junit.jupiter.api.Assertions.assertNull
import org.junit.jupiter.api.Test
import remotedevices.link.LinkException
import remotedevices.link.LinkPair
import remotedevices.link.LinkProblem
import remotedevices.link.identity.PeerId
import remotedevices.link.messages.MessageType
import remotedevices.link.messages.Refused
import remotedevices.link.problemOf
import remotedevices.link.result
import java.io.IOException
import java.util.concurrent.CompletableFuture

class PairingWindowTest {
    private var now = 0L
    private val window = PairingWindow { now }
    private val trusted = mutableListOf<PeerId>()

    @Test
    fun `both sides trust each other and the code is used up`() {
        window.open()
        LinkPair.open().use { pair ->
            val agent = greeted(pair)
            val name = request(pair, window.current!!.code)
            agent.result()
            assertEquals("Móvil ñ", name)
        }
        assertEquals(listOf(LinkPair.viewerIdentity.id), trusted)
        assertNull(window.current)
    }

    @Test
    fun `three wrong codes close it`() {
        window.open()
        repeat(3) { attempt ->
            assertEquals(3 - attempt, window.current!!.attemptsLeft)
            LinkPair.open().use { pair ->
                val agent = greeted(pair)
                assertEquals(LinkProblem.WRONG_CODE, problemOf { request(pair, wrong(window.current!!.code)) })
                assertEquals(LinkProblem.WRONG_CODE, problemOf { agent.result() })
            }
        }
        assertNull(window.current)
        assertEquals(LinkProblem.PAIRING_CLOSED, LinkPair.open().use { problemOf { accept(it).result() } })
        assertEquals(emptyList<PeerId>(), trusted)
    }

    @Test
    fun `leaving half way costs an attempt`() {
        window.open()
        LinkPair.open().use { pair ->
            val agent = accept(pair)
            pair.viewer.expect(MessageType.WELCOME)
            assertEquals(LinkProblem.BUSY, LinkPair.open().use { problemOf { accept(it).result() } })
            pair.viewer.close()
            assertEquals(LinkProblem.CLOSED, problemOf { agent.result() })
        }
        assertEquals(2, window.current!!.attemptsLeft)
    }

    @Test
    fun `the code expires`() {
        window.open()
        val code = window.current!!.code
        now += PairingWindow.OPEN_FOR - 1
        assertEquals(1, window.current!!.millisecondsLeft)
        now += 1
        assertNull(window.current)
        window.open()
        assertNotEquals(code, window.current!!.code)
        window.close()
        assertNull(window.current)
    }

    @Test
    fun `if the trust cannot be saved the other side does not save it either`() {
        window.open()
        LinkPair.open().use { pair ->
            val agent = LinkPair.background {
                pair.agent.use { pipe ->
                    pipe.expect(MessageType.HELLO)
                    window.accept(pipe, LinkPair.agentIdentity.id, "Móvil") { throw IOException("Disco lleno") }
                }
            }
            assertEquals(LinkProblem.CLOSED, problemOf { request(pair, window.current!!.code) })
            assertEquals(IOException::class.java, runCatching { agent.result() }.exceptionOrNull()!!.javaClass)
        }
        assertEquals(2, window.current!!.attemptsLeft)
    }

    @Test
    fun `the code is not written anywhere by accident`() {
        window.open()
        assertFalse(window.current!!.code in window.current.toString())
    }

    /** Lo que hace quien espera conexiones: después de un error dice cuál. */
    private fun accept(pair: LinkPair): CompletableFuture<Unit> = LinkPair.background {
        try {
            window.accept(pair.agent, LinkPair.agentIdentity.id, "Móvil ñ") { trusted += it }
        } catch (error: LinkException) {
            if (error.problem != LinkProblem.CLOSED) pair.agent.write(MessageType.REFUSED, Refused(error.problem).write())
            throw error
        }
    }

    private fun greeted(pair: LinkPair): CompletableFuture<Unit> = LinkPair.background {
        pair.agent.expect(MessageType.HELLO)
        accept(pair).result()
    }

    private fun request(pair: LinkPair, code: String) = PairingRequest.send(pair.viewer, LinkPair.viewerIdentity, "Visor", code)

    private fun wrong(code: String) = (if (code[0] == '1') '2' else '1') + code.drop(1)
}
