package remotedevices.phone.screen

import remotedevices.link.LinkException
import remotedevices.link.messages.Message
import remotedevices.link.messages.MessageType
import remotedevices.link.messages.PayloadReader
import remotedevices.link.messages.ScreenFrame
import remotedevices.link.messages.ScreenFrameShown
import remotedevices.link.messages.ScreenInfo
import remotedevices.link.messages.ScreenList
import remotedevices.link.messages.ScreenState
import remotedevices.link.messages.StartScreen
import remotedevices.link.transport.LinkSession
import remotedevices.link.transport.SendPriority
import remotedevices.phone.PhoneFeature
import java.util.concurrent.TimeUnit
import java.util.concurrent.locks.ReentrantLock
import kotlin.concurrent.thread
import kotlin.concurrent.withLock

/** Manda la pantalla del móvil al visor mientras la pida. Si no cambia nada, no comprime ni envía nada. */
class ScreenFeature(private val session: LinkSession, private val source: ScreenSource) : PhoneFeature {
    private val flow = FlowControl()
    private val gate = ReentrantLock()
    private val changed = gate.newCondition()

    /** Cada petición es una distinta, aunque pida lo mismo: así se sabe que hay que empezar de nuevo. */
    private class Request(val start: StartScreen?)

    private var request = Request(null)
    private var isStopped = false

    // Solo los usa el hilo de la pantalla.
    private var announced: ScreenInfo = source.screen
    private var state: ScreenState? = null

    private val worker: Thread

    init {
        session.post(MessageType.SCREEN_LIST, ScreenList(listOf(announced)).write())
        worker = thread(isDaemon = true, name = "Phone screen") { run() }
    }

    override fun handle(message: Message): Boolean {
        when (message.type) {
            MessageType.SCREEN_START -> change(StartScreen.read(message))
            MessageType.SCREEN_STOP -> {
                message.parseEmpty()
                change(null)
            }
            MessageType.SCREEN_FRAME_SHOWN -> if (!flow.shown(ScreenFrameShown.read(message).time)) throw PayloadReader.malformed()
            else -> return false
        }
        return true
    }

    override fun close() {
        gate.withLock { isStopped = true }
        change(null)
        worker.join()
    }

    private fun change(start: StartScreen?) {
        gate.withLock {
            request = Request(start)
            changed.signalAll()
        }
        flow.wake()
    }

    private fun run() {
        var last: Request? = null
        while (true) {
            val current = gate.withLock {
                while (!isStopped && request.start == null) changed.await()
                if (isStopped) return
                request
            }
            if (current !== last) state = null
            last = current
            try {
                show(current, current.start!!)
            } catch (_: LinkException) {
                // Terminó la conexión. Quien la atiende ya lo sabe y cierra esto.
                pause(current, ScreenState.FAILED)
            } catch (_: ScreenChangedException) {
                announce()
            } catch (error: ScreenUnavailableException) {
                report(error.state)
                pause(current, error.state)
                announce()
            } catch (_: RuntimeException) {
                // Los codificadores de cada fabricante fallan a su manera, y eso no puede tumbar la app.
                report(ScreenState.FAILED)
                pause(current, ScreenState.FAILED)
            }
        }
    }

    private fun show(current: Request, start: StartScreen) = source.open(start.halfSize).use { capture ->
        announce()
        val frameTime = 1_000_000_000L / start.framesPerSecond
        var sentAt = System.nanoTime() - frameTime
        var sentQp = FlowControl.BEST_QP
        while (isWanted(current)) {
            // Se espera antes de capturar, no después: así lo que se manda es siempre lo más nuevo.
            if (!flow.await(LONGEST_WAIT)) continue
            val early = frameTime - (System.nanoTime() - sentAt)
            if (early > 0) TimeUnit.NANOSECONDS.sleep(early)

            var qp = flow.qp
            var picture = capture.next(qp, LONGEST_WAIT)
            if (picture == null && sentQp > FlowControl.BEST_QP) {
                // Lo último salió con peor calidad para no llegar tarde, y ya no hay prisa.
                flow.settle()
                qp = flow.qp
                picture = capture.again(qp)
            }
            if (picture == null) continue

            sentAt = System.nanoTime()
            sentQp = qp
            report(ScreenState.SHOWING)
            flow.sent(picture.time)
            val header = ScreenFrame(picture.isKeyFrame, capture.width, capture.height, picture.time, picture.data).writeHeader()
            session.send(MessageType.SCREEN_FRAME, header, picture.data, SendPriority.SCREEN)
        }
    }

    private fun isWanted(current: Request) = gate.withLock { request === current && !isStopped }

    /** Un no de la persona dura hasta que el visor lo vuelva a pedir; lo demás se reintenta solo. */
    private fun pause(current: Request, state: ScreenState) = gate.withLock {
        var left = if (state == ScreenState.DENIED) Long.MAX_VALUE else RETRY_EVERY
        while (left > 0 && request === current && !isStopped) left = changed.awaitNanos(left)
    }

    private fun report(next: ScreenState) {
        if (state != next) {
            state = next
            session.post(MessageType.SCREEN_STATE, next.write())
        }
    }

    private fun announce() {
        val now = source.screen
        if (now != announced) {
            announced = now
            session.post(MessageType.SCREEN_LIST, ScreenList(listOf(now)).write())
        }
    }

    private companion object {
        // Lo que se espera una imagen antes de mirar si hay algo más que hacer, en milisegundos.
        const val LONGEST_WAIT = 250L
        const val RETRY_EVERY = 500_000_000L
    }
}
