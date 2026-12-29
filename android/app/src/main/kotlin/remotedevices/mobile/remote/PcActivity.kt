package remotedevices.mobile.remote

import android.app.Activity
import android.content.Context
import android.content.Intent
import android.os.Build
import android.os.Bundle
import android.view.Surface
import android.view.View
import android.view.WindowInsets
import android.view.WindowInsetsController
import android.widget.PopupMenu
import android.widget.TextView
import remotedevices.link.LinkException
import remotedevices.link.identity.PeerId
import remotedevices.link.identity.TrustedPeer
import remotedevices.link.messages.ScreenInfo
import remotedevices.link.messages.ScreenState
import remotedevices.link.messages.StartScreen
import remotedevices.mobile.PhoneApp
import remotedevices.mobile.R
import remotedevices.mobile.ui.Background
import remotedevices.mobile.ui.avoidSystemBars
import remotedevices.mobile.ui.explain
import remotedevices.pc.Attempt
import remotedevices.pc.PcConnection

/** Ver y manejar un PC. La conexión dura mientras esta pantalla esté a la vista. */
class PcActivity : Activity() {
    private lateinit var peer: TrustedPeer
    private lateinit var keyBar: KeyBar
    private val picture by lazy { findViewById<PcPictureView>(R.id.picture) }
    private var attempt: Attempt? = null
    private var connection: PcConnection? = null
    private var isPlaying = false
    private var screens = emptyList<ScreenInfo>()
    private var chosen: ScreenInfo? = null
    private var isLight = false

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        val found = PeerId.parse(intent.getStringExtra(PEER).orEmpty())?.let((application as PhoneApp).pcs::find)
        if (found == null) return finish()
        peer = found
        setContentView(R.layout.pc)
        findViewById<View>(R.id.page).avoidSystemBars()
        picture.contentDescription = getString(R.string.remote_picture, peer.name)
        keyBar = KeyBar(findViewById(R.id.keys), picture.modifiers)
        picture.modifiersChanged = keyBar::refresh
        picture.surfaceReady = ::play
        findViewById<View>(R.id.keyboard).setOnClickListener { picture.showKeyboard() }
        findViewById<View>(R.id.menu).setOnClickListener(::showMenu)
        findViewById<View>(R.id.again).setOnClickListener { connect() }
    }

    override fun onStart() {
        super.onStart()
        if (!isFinishing) connect()
    }

    /** Fuera de la vista no se sigue viendo ni manejando nada. */
    override fun onStop() {
        disconnect()
        super.onStop()
    }

    override fun onWindowFocusChanged(hasFocus: Boolean) {
        super.onWindowFocusChanged(hasFocus)
        if (hasFocus) hideSystemBars()
    }

    private fun connect() {
        disconnect()
        val mine = Attempt()
        attempt = mine
        cover(getString(R.string.remote_connecting, peer.name))
        val connector = { (application as PhoneApp).connector }
        Background.run({ connector().connect(peer, mine) }) { result ->
            if (attempt !== mine) {
                result.getOrNull()?.let(::close)
                return@run
            }
            attempt = null
            result.fold(::show) { cover(getString(explain(it)), canRetry = true) }
        }
    }

    private fun disconnect() {
        attempt?.let { Background.run(it::close) {} }
        connection?.let(::close)
        attempt = null
        connection = null
        isPlaying = false
        if (::keyBar.isInitialized) {
            keyBar.text = null
            picture.release()
        }
    }

    /** Despedirse toca la red, y eso no se hace en el hilo de la vista. */
    private fun close(connection: PcConnection) = Background.run(connection::close) {}

    private fun show(opened: PcConnection) {
        connection = opened
        cover(getString(R.string.remote_waiting))
        with(opened.screen) {
            onScreens = { list -> whileOpen(opened) { showScreens(opened, list) } }
            onState = { state -> whileOpen(opened) { showState(state) } }
            onCursorShape = { shape -> whileOpen(opened) { picture.changeCursor(shape) } }
            onCursorPosition = { position -> whileOpen(opened) { picture.moveCursor(position) } }
        }
        opened.input.onState = { state -> whileOpen(opened) { warn(explain(state)) } }
        opened.onEnded { reason -> whileOpen(opened) { ended(reason) } }
        keyBar.text = picture.control(opened.input)
        opened.start()
        picture.surface()?.let(::play)
    }

    /** Los avisos llegan en el hilo de la red, y puede que ya no haga falta atenderlos. */
    private fun whileOpen(opened: PcConnection, action: () -> Unit) {
        Background.main.post { if (connection === opened) action() }
    }

    private fun play(surface: Surface) {
        val opened = connection
        if (opened == null || isPlaying) return surface.release()
        isPlaying = true
        VideoPlayer(
            opened.screen,
            surface,
            sized = { width, height ->
                if (connection === opened) {
                    picture.setPicture(width, height)
                    uncover()
                }
            },
            failed = {
                if (connection === opened) {
                    disconnect()
                    cover(getString(R.string.remote_video_failed), canRetry = true)
                }
            },
        ).start()
    }

    private fun ended(reason: LinkException) {
        disconnect()
        cover(getString(explain(reason)), canRetry = true)
    }

    /** Al conectar elige la principal. Después conserva la elegida mientras exista. */
    private fun showScreens(opened: PcConnection, list: List<ScreenInfo>) {
        screens = list
        val wanted = list.find { it.id == chosen?.id } ?: list.find { it.isPrimary } ?: list.firstOrNull() ?: return
        if (wanted.id != opened.screen.current) choose(wanted)
    }

    private fun choose(screen: ScreenInfo) {
        chosen = screen
        connection?.screen?.show(StartScreen(screen.id, isLight, FRAMES_PER_SECOND))
    }

    private fun showState(state: ScreenState) {
        // Con una pantalla protegida se tapa, para que no parezca que lo último sigue ahí.
        explain(state)?.let { cover(getString(it)) } ?: uncover()
    }

    private fun showMenu(anchor: View) {
        PopupMenu(this, anchor).run {
            if (screens.size > 1) {
                for (screen in screens) {
                    val name = if (screen.width > 0) {
                        getString(R.string.remote_screen_choice, screen.name, screen.width, screen.height)
                    } else {
                        screen.name
                    }
                    menu.add(SCREENS, 0, 0, name).setChecked(screen.id == chosen?.id).setOnMenuItemClickListener {
                        choose(screen)
                        true
                    }
                }
                menu.setGroupCheckable(SCREENS, true, true)
            }
            menu.add(R.string.remote_light).setCheckable(true).setChecked(isLight).setOnMenuItemClickListener {
                isLight = !isLight
                chosen?.let(::choose)
                true
            }
            menu.add(R.string.remote_exit).setOnMenuItemClickListener {
                finish()
                true
            }
            show()
        }
    }

    private fun cover(text: String, canRetry: Boolean = false) {
        findViewById<TextView>(R.id.status).text = text
        findViewById<View>(R.id.again).visibility = if (canRetry) View.VISIBLE else View.GONE
        findViewById<View>(R.id.cover).visibility = View.VISIBLE
        warn(null)
    }

    private fun uncover() {
        findViewById<View>(R.id.cover).visibility = View.GONE
    }

    private fun warn(text: Int?) = with(findViewById<TextView>(R.id.warning)) {
        if (text != null) setText(text)
        visibility = if (text != null) View.VISIBLE else View.GONE
    }

    private fun hideSystemBars() {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.R) {
            window.insetsController?.run {
                hide(WindowInsets.Type.systemBars())
                systemBarsBehavior = WindowInsetsController.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE
            }
        } else {
            @Suppress("DEPRECATION")
            window.decorView.systemUiVisibility = View.SYSTEM_UI_FLAG_FULLSCREEN or View.SYSTEM_UI_FLAG_HIDE_NAVIGATION or
                View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY or View.SYSTEM_UI_FLAG_LAYOUT_STABLE
        }
    }

    companion object {
        private const val PEER = "peer"
        private const val SCREENS = 1

        // De sobra para trabajar en un PC, y la mitad de batería que con sesenta.
        private const val FRAMES_PER_SECOND = 30

        fun open(context: Context, peer: TrustedPeer) =
            context.startActivity(Intent(context, PcActivity::class.java).putExtra(PEER, peer.id.value))
    }
}
