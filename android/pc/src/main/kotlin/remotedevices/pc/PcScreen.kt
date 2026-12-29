package remotedevices.pc

import remotedevices.link.messages.CursorPosition
import remotedevices.link.messages.CursorShape
import remotedevices.link.messages.Message
import remotedevices.link.messages.MessageType
import remotedevices.link.messages.ScreenFrame
import remotedevices.link.messages.ScreenFrameShown
import remotedevices.link.messages.ScreenInfo
import remotedevices.link.messages.ScreenList
import remotedevices.link.messages.ScreenState
import remotedevices.link.messages.StartScreen
import remotedevices.link.transport.LinkSession
import java.util.concurrent.locks.ReentrantLock
import kotlin.concurrent.withLock

/** La pantalla del PC. Los avisos llegan en el hilo que lee la red. */
class PcScreen internal constructor(private val link: LinkSession) {
    private val gate = ReentrantLock()
    private val arrived = gate.newCondition()
    private val frames = ArrayDeque<ScreenFrame>()
    private var reading: Long? = null

    /** Llegó la lista de pantallas, o cambió. */
    @Volatile
    var onScreens: (List<ScreenInfo>) -> Unit = {}

    @Volatile
    var onState: (ScreenState) -> Unit = {}

    @Volatile
    var onCursorShape: (CursorShape) -> Unit = {}

    @Volatile
    var onCursorPosition: (CursorPosition) -> Unit = {}

    /** La que se pidió, o vacío si todavía ninguna. */
    @Volatile
    var current = ""
        private set

    init {
        link.onEnded { gate.withLock { arrived.signalAll() } }
    }

    /** Pide ver una pantalla, o cambia la que se ve. */
    fun show(request: StartScreen) {
        current = request.screenId
        link.post(MessageType.SCREEN_START, request.write())
    }

    fun stop() = link.post(MessageType.SCREEN_STOP)

    /**
     * Espera la imagen siguiente. Pedirla quiere decir que la anterior ya se decodificó: el PC espera ese aviso para seguir.
     *
     * @return Nada cuando terminó la conexión.
     */
    fun nextFrame(): ScreenFrame? {
        reading?.let { link.post(MessageType.SCREEN_FRAME_SHOWN, ScreenFrameShown(it).write()) }
        reading = null
        return gate.withLock {
            while (frames.isEmpty() && link.endedBy == null) arrived.await()
            frames.removeFirstOrNull()?.takeIf { link.endedBy == null }
        }?.also { reading = it.time }
    }

    internal fun handle(message: Message): Boolean {
        when (message.type) {
            MessageType.SCREEN_FRAME -> {
                val frame = ScreenFrame.read(message)
                gate.withLock {
                    frames.addLast(frame)
                    arrived.signal()
                }
            }
            MessageType.SCREEN_LIST -> onScreens(ScreenList.read(message).screens)
            MessageType.SCREEN_STATE -> onState(ScreenState.read(message))
            MessageType.CURSOR_SHAPE -> onCursorShape(CursorShape.read(message))
            MessageType.CURSOR_POSITION -> onCursorPosition(CursorPosition.read(message))
            else -> return false
        }
        return true
    }
}
