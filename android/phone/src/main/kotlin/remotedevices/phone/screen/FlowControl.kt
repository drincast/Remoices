package remotedevices.phone.screen

import remotedevices.link.transport.LinkClock
import java.util.concurrent.TimeUnit
import java.util.concurrent.locks.ReentrantLock
import kotlin.concurrent.withLock

/**
 * Decide cuándo se puede mandar otra imagen y con qué calidad, según lo que tarda el visor en mostrar las anteriores. Así,
 * con una red lenta la imagen llega algo peor en vez de llegar tarde.
 */
internal class FlowControl(private val clock: () -> Long = { LinkClock.ticks / LinkClock.TICKS_PER_MILLISECOND }) {
    private val gate = ReentrantLock()
    private val shown = gate.newCondition()
    private val inFlight = ArrayDeque<Sent>()
    private var quick = 0

    var qp = BEST_QP
        get() = gate.withLock { field }
        private set

    fun sent(id: Long) = gate.withLock { inFlight.addLast(Sent(id, clock())) }

    /** El visor mostró una imagen. Devuelve falso si no es la que tocaba. */
    fun shown(id: Long): Boolean = gate.withLock {
        val oldest = inFlight.removeFirstOrNull() ?: return false
        if (oldest.id != id) return false
        adapt(clock() - oldest.at)
        shown.signalAll()
        true
    }

    /** Espera a que haya sitio para otra imagen. Devuelve falso si se acabó el tiempo o la despertaron. */
    fun await(limit: Long): Boolean = gate.withLock {
        if (inFlight.size >= MAXIMUM_IN_FLIGHT) shown.await(limit, TimeUnit.MILLISECONDS)
        inFlight.size < MAXIMUM_IN_FLIGHT
    }

    /** Hay calma: lo próximo puede ir con la mejor calidad. */
    fun settle() = gate.withLock { qp = BEST_QP }

    /** Deja de esperar, porque hay otra cosa que mirar. */
    fun wake() = gate.withLock { shown.signalAll() }

    private fun adapt(delay: Long) {
        if (delay > SLOW) {
            qp = minOf(qp + 3, WORST_QP)
            quick = 0
        } else if (delay < FAST && ++quick >= 5) {
            qp = maxOf(qp - 1, BEST_QP)
            quick = 0
        }
    }

    private class Sent(val id: Long, val at: Long)

    companion object {
        /** Calidad normal: el texto se lee sin manchas. */
        const val BEST_QP = 24
        const val WORST_QP = 39

        // Una viaja, otra se decodifica y otra ya se está preparando.
        private const val MAXIMUM_IN_FLIGHT = 3
        private const val SLOW = 180L
        private const val FAST = 90L
    }
}
