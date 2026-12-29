package remotedevices.link.transport

import remotedevices.link.LinkException
import remotedevices.link.LinkProblem
import remotedevices.link.identity.PeerId
import remotedevices.link.messages.Message
import remotedevices.link.messages.MessageType
import remotedevices.link.messages.PayloadReader
import remotedevices.link.messages.PayloadWriter
import remotedevices.link.messages.Refused
import remotedevices.link.messages.Slice
import java.io.Closeable
import java.util.concurrent.CountDownLatch
import java.util.concurrent.TimeUnit
import java.util.concurrent.locks.ReentrantLock
import kotlin.concurrent.thread
import kotlin.concurrent.withLock

/** Orden de salida cuando hay varias cosas esperando. */
enum class SendPriority {
    /** Ratón, teclado y avisos: nunca esperan detrás de la imagen. */
    CONTROL,

    /** Imagen. */
    SCREEN,
}

/**
 * Conexión abierta entre dos equipos emparejados. Un hilo lee y otro escribe. Si el otro deja de responder se cierra sola,
 * y con cada saludo mide el tiempo de ida y vuelta y la diferencia entre los dos relojes.
 *
 * @param pipe Conexión con el saludo ya terminado. Queda a cargo de esta sesión.
 * @param silenceLimit Cuánto puede callar el otro antes de darlo por perdido, en milisegundos.
 */
class LinkSession(private val pipe: MessagePipe, private val silenceLimit: Int = 10_000) : Closeable {
    private val gate = ReentrantLock()
    private val something = gate.newCondition()
    private val waiting = SendPriority.entries.map { ArrayDeque<Outgoing>() }
    private val listeners = mutableListOf<(LinkException) -> Unit>()

    private val readerDone = CountDownLatch(1)
    private var reader: Thread? = null

    @Volatile
    private var reason: LinkException? = null

    /** Motivo que se eligió aquí al cerrar. Vale más que el que se vea en la red mientras se cierra. */
    @Volatile
    private var chosen: LinkException? = null

    /** Tiempo de ida y vuelta de la red en pasos de 100 ns, o -1 hasta la primera medida. */
    @Volatile
    var roundTrip = -1L
        private set

    /** Lo que hay que sumar a la hora de este equipo para tener la del otro. */
    @Volatile
    var clockOffset = 0L
        private set

    val peer: PeerId get() = pipe.peer

    /** Por qué terminó, o nada si sigue abierta. */
    val endedBy: LinkException? get() = reason

    init {
        pipe.limit = MessagePipe.SESSION_LIMIT
    }

    /** Avisa una sola vez, con el motivo. Si ya terminó, avisa en el momento. */
    fun onEnded(listener: (LinkException) -> Unit) {
        val already = gate.withLock { reason.also { if (it == null) listeners += listener } }
        already?.let(listener)
    }

    /** @param receive Recibe cada mensaje en el hilo que lee. Si falla, la conexión se cierra. */
    fun start(receive: (Message) -> Unit) {
        pipe.channel.setSilenceLimit(silenceLimit)
        reader = thread(isDaemon = true, name = "Link read") {
            readAll(receive)
            readerDone.countDown()
        }
        thread(isDaemon = true, name = "Link write") { writeAll() }
    }

    /** Pone un mensaje en la fila y sigue. Si la conexión ya terminó, se pierde sin más. */
    fun post(type: Int, payload: ByteArray = ByteArray(0)) = enqueue(Outgoing(type, payload, Slice.EMPTY), SendPriority.CONTROL)

    /** Espera a que el mensaje salga, para no acumular más de lo que la red puede llevar. */
    fun send(type: Int, payload: ByteArray, more: Slice, priority: SendPriority) {
        val item = Outgoing(type, payload, more)
        enqueue(item, priority)
        item.done.await()
        if (!item.sent) throw reason!!
    }

    /** Se despide y cierra. */
    fun close(problem: LinkProblem) {
        val reason = LinkException(problem, "Se cerró la conexión desde este equipo.")
        val goodbye = Outgoing(MessageType.GOODBYE, Refused(problem).write(), Slice.EMPTY)
        gate.withLock { if (chosen == null) chosen = reason }
        enqueue(goodbye, SendPriority.CONTROL)

        // El otro corta al leer la despedida. Cortar antes que él podría borrarla de la red, y no sabría el motivo.
        val limit = System.nanoTime() + GOODBYE_WAIT
        if (goodbye.done.await(GOODBYE_WAIT, TimeUnit.NANOSECONDS) && Thread.currentThread() != reader) {
            readerDone.await(limit - System.nanoTime(), TimeUnit.NANOSECONDS)
        }
        end(reason)
    }

    override fun close() = close(LinkProblem.CLOSED)

    private fun readAll(receive: (Message) -> Unit) {
        try {
            while (true) {
                val message = pipe.read()
                when (message.type) {
                    MessageType.PING ->
                        post(MessageType.PONG, PayloadWriter().i64(message.parse { i64() }).i64(LinkClock.ticks).written)
                    MessageType.PONG -> message.parse { measure(i64(), i64()) }
                    MessageType.GOODBYE -> throw LinkException(Refused.read(message).problem, "El otro equipo cerró la conexión.")
                    else -> receive(message)
                }
            }
        } catch (error: LinkException) {
            end(error)
        } catch (error: Exception) {
            // Lo que llega de fuera no puede tumbar la app, venga como venga.
            end(LinkException(LinkProblem.PROTOCOL, "No se pudo atender un mensaje del otro equipo.", error))
        }
    }

    private fun writeAll() {
        var nextPing = LinkClock.ticks
        try {
            while (reason == null) {
                val now = LinkClock.ticks
                if (now >= nextPing) {
                    pipe.write(MessageType.PING, PayloadWriter().i64(now).written)
                    nextPing = now + PING_EVERY
                }
                val item = take(nextPing) ?: continue
                try {
                    pipe.write(item.type, item.payload, item.more)
                    item.sent = true
                } catch (error: LinkException) {
                    end(error)
                } finally {
                    item.done.countDown()
                }
            }
        } catch (error: LinkException) {
            end(error)
        }
    }

    /** El siguiente por orden, o nada si toca saludar o ya terminó. */
    private fun take(until: Long): Outgoing? = gate.withLock {
        while (reason == null) {
            waiting.firstOrNull { it.isNotEmpty() }?.let { return it.removeFirst() }
            val left = (until - LinkClock.ticks) * 100
            if (left <= 0) return null
            something.awaitNanos(left)
        }
        null
    }

    private fun enqueue(item: Outgoing, priority: SendPriority) {
        val overflow = gate.withLock {
            if (reason != null) {
                item.done.countDown()
                return
            }
            val queue = waiting[priority.ordinal]
            queue.addLast(item)
            something.signal()
            queue.size > MAXIMUM_WAITING
        }
        if (overflow) end(LinkException(LinkProblem.CLOSED, "El otro equipo dejó de recibir."))
    }

    private fun end(seen: LinkException) {
        val error: LinkException
        val interested = gate.withLock {
            if (reason != null) return
            error = chosen ?: seen
            reason = error
            something.signalAll()
            for (queue in waiting) {
                queue.forEach { it.done.countDown() }
                queue.clear()
            }
            listeners.toList()
        }
        pipe.close()
        interested.forEach { it(error) }
    }

    private fun measure(sent: Long, theirs: Long) {
        val now = LinkClock.ticks
        val measured = now - sent
        if (measured < 0 || measured > silenceLimit * LinkClock.TICKS_PER_MILLISECOND) throw PayloadReader.malformed()

        // La medida más corta es la que menos esperó en el camino; las demás solo cuentan si la red cambió.
        val best = roundTrip
        if (best < 0 || measured <= best * 3 / 2) clockOffset = theirs - (sent + now) / 2
        roundTrip = if (best < 0) measured else (best * 3 + measured) / 4
    }

    private class Outgoing(val type: Int, val payload: ByteArray, val more: Slice) {
        val done = CountDownLatch(1)

        @Volatile
        var sent = false
    }

    private companion object {
        const val MAXIMUM_WAITING = 4096
        const val PING_EVERY = 2_000 * LinkClock.TICKS_PER_MILLISECOND
        const val GOODBYE_WAIT = 200_000_000L
    }
}
