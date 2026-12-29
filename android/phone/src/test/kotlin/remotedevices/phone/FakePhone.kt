package remotedevices.phone

import remotedevices.link.identity.MachineIdentity
import remotedevices.link.identity.PeerStore
import remotedevices.link.messages.InputState
import remotedevices.link.messages.RemoteKey
import remotedevices.link.messages.ScreenInfo
import remotedevices.link.messages.ScreenState
import remotedevices.link.messages.Slice
import remotedevices.link.pairing.PairingWindow
import remotedevices.link.transport.LinkClock
import remotedevices.phone.input.InputFeature
import remotedevices.phone.input.PhoneButton
import remotedevices.phone.input.PhoneHands
import remotedevices.phone.input.Stroke
import remotedevices.phone.screen.EncodedPicture
import remotedevices.phone.screen.ScreenCapture
import remotedevices.phone.screen.ScreenChangedException
import remotedevices.phone.screen.ScreenFeature
import remotedevices.phone.screen.ScreenSource
import remotedevices.phone.screen.ScreenUnavailableException
import java.io.Closeable
import java.io.File
import java.net.InetAddress
import java.util.concurrent.CopyOnWriteArrayList
import java.util.concurrent.Executors
import java.util.concurrent.LinkedBlockingQueue
import java.util.concurrent.TimeUnit

/** Un móvil sin Android: la red, el emparejamiento y las decisiones son los de verdad; la pantalla y el dedo, inventados. */
class FakePhone(folder: File, admits: (InetAddress) -> Boolean = { true }) : Closeable {
    val identity = MachineIdentity.create()
    val pairing = PairingWindow()
    val peers = PeerStore(File(folder, "peers"))
    val notice = FakeNotice()
    val screen = FakeScreen()
    val hands = FakeHands()
    val host = PhoneHost(
        PhoneHostOptions(
            "Móvil de prueba ñ", identity, peers, pairing, notice,
            listOf({ ScreenFeature(it, screen) }, { InputFeature(it, hands) }),
            port = 0,
            admits,
        ),
    ).apply { start() }

    val address = "127.0.0.1:${host.port}"

    override fun close() {
        host.close()
        hands.close()
    }
}

class FakeNotice : ConnectionNotice {
    val seen = CopyOnWriteArrayList<String>()

    @Volatile
    var isAllowed = true

    override fun show(peerName: String): Boolean {
        seen += peerName
        return isAllowed
    }

    override fun hide() {
        seen += "-"
    }
}

/** Una pantalla en la que solo se ve lo que se le pinta. */
class FakeScreen : ScreenSource {
    private val painted = LinkedBlockingQueue<ByteArray>()

    /** Lo que se pidió abrir y lo que se comprimió. */
    val log = CopyOnWriteArrayList<String>()

    @Volatile
    override var screen = ScreenInfo("phone", "Móvil", 1080, 2400, true)
        private set

    @Volatile
    var unavailable: ScreenState? = null

    fun paint(picture: ByteArray) {
        painted += picture
    }

    fun turn() {
        screen = screen.copy(width = screen.height, height = screen.width)
    }

    override fun open(halfSize: Boolean): ScreenCapture {
        unavailable?.let { throw ScreenUnavailableException(it) }
        val opened = screen
        log += "open ${opened.width}x${opened.height}${if (halfSize) " half" else ""}"
        return object : ScreenCapture {
            override val width = if (halfSize) opened.width / 2 else opened.width
            override val height = if (halfSize) opened.height / 2 else opened.height
            private var isKeyFrame = true
            private var last = ByteArray(0)

            override fun next(qp: Int, limit: Long): EncodedPicture? {
                unavailable?.let { throw ScreenUnavailableException(it) }
                if (screen != opened) throw ScreenChangedException()
                last = painted.poll(limit, TimeUnit.MILLISECONDS) ?: return null
                if (screen != opened) {
                    // Giró mientras se esperaba: esa imagen ya es de la pantalla nueva.
                    painted += last
                    throw ScreenChangedException()
                }
                return encode(qp)
            }

            override fun again(qp: Int): EncodedPicture = encode(qp)

            override fun close() {
                log += "close"
            }

            private fun encode(qp: Int): EncodedPicture {
                log += "qp $qp"
                return EncodedPicture(isKeyFrame, LinkClock.ticks, Slice(last, 0, last.size)).also { isKeyFrame = false }
            }
        }
    }
}

/** Unas manos que apuntan lo que se les pide y terminan cada trozo cuando toca. */
class FakeHands : PhoneHands, Closeable {
    private val timer = Executors.newSingleThreadScheduledExecutor()

    val done = CopyOnWriteArrayList<String>()
    val strokes = CopyOnWriteArrayList<Stroke>()

    @Volatile
    var isRefusing = false

    @Volatile
    override var state = InputState.READY
        set(value) {
            field = value
            onStateChanged()
        }

    @Volatile
    override var onStateChanged: () -> Unit = {}

    override fun draw(stroke: Stroke, done: (Boolean) -> Unit): Boolean {
        if (isRefusing) return false
        strokes += stroke
        timer.schedule({ done(true) }, stroke.delay + stroke.duration, TimeUnit.MILLISECONDS)
        return true
    }

    override fun press(button: PhoneButton) = note("$button")

    override fun press(key: RemoteKey, held: Int) = note("$key $held")

    override fun press(character: Char, held: Int) = note("'$character' $held")

    override fun type(text: String) = note("type $text")

    override fun close() {
        timer.shutdownNow()
    }

    private fun note(what: String): Boolean {
        if (!isRefusing) done += what
        return !isRefusing
    }
}
