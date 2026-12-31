package remoices.pc

import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Test
import org.junit.jupiter.api.io.TempDir
import remoices.link.identity.MachineIdentity
import remoices.link.identity.PeerStore
import remoices.link.messages.HeldKeys
import remoices.link.messages.RemoteKey
import remoices.link.messages.ScreenInfo
import remoices.link.messages.StartScreen
import remoices.pc.keyboard.ModifierKeys
import remoices.pc.keyboard.RemoteText
import remoices.pc.touch.Finger
import remoices.pc.touch.TouchGestures
import remoices.pc.touch.Viewport
import remoices.testing.InteropProgram
import remoices.testing.XDesktop
import remoices.testing.eventually
import java.io.File
import java.util.concurrent.LinkedBlockingQueue
import java.util.concurrent.TimeUnit

/** De los dedos y el teclado del móvil a un programa cualquiera de un Linux de verdad. */
class RealDesktopTest {
    @TempDir
    lateinit var folder: File

    @Test
    fun `fingers and accents reach a real program`() = XDesktop().use { desktop ->
        InteropProgram(desktop.name).use { agent ->
            val phone = PcConnector(MachineIdentity.create(), PeerStore(File(folder, "peers")), "Móvil")
            phone.connect(phone.pair(PcAddress("127.0.0.1", agent.port), agent.newCode())).use { use(it, desktop) }
        }
    }

    private fun use(connection: PcConnection, desktop: XDesktop) {
        val screens = LinkedBlockingQueue<List<ScreenInfo>>()
        connection.screen.onScreens = screens::add
        connection.start()
        val screen = screens.poll(5, TimeUnit.SECONDS)!!.single()
        connection.screen.show(StartScreen(screen.id, false, 30))
        val frame = connection.screen.nextFrame()!!
        assertEquals(XDesktop.WIDTH to XDesktop.HEIGHT, frame.width to frame.height)

        // Un móvil de pie: la pantalla del PC se ve pequeña, en el centro.
        val viewport = Viewport().apply {
            setView(1080, 2200)
            setPicture(frame.width, frame.height)
        }
        val modifiers = ModifierKeys()
        val gestures = TouchGestures(connection.input, viewport, modifiers, 2.6, { _, _ -> {} }, {}, {})
        fun tap(x: Int, y: Int) {
            val finger = Finger(0, viewport.left + x * viewport.scale, viewport.top + y * viewport.scale)
            gestures.down(finger, 0)
            gestures.up(0, 50)
        }

        tap(600, 440)
        // El lugar 1 es el último píxel y no el que sigue, así que un dedo cae como mucho a un píxel.
        eventually("X=599 Y=439") { desktop.start("xdotool", "getmouselocation", "--shell").readLines().take(2).joinToString(" ") }

        val typed = desktop.start("zenity", "--entry", "--text", "prueba")
        // En un equipo recién encendido y ocupado, como los de GitHub, abrir un programa por primera vez puede pasar de 5 segundos.
        eventually(true, seconds = 30) { desktop.start("xdotool", "search", "--onlyvisible", "--class", "zenity").readLine() != null }
        Thread.sleep(500) // el programa ya tiene ventana, y aún se está dibujando
        tap(30, 60)
        val text = RemoteText(connection.input, modifiers) {}
        text.commit("esto se borra")
        modifiers.touch(HeldKeys.CONTROL)
        text.compose("a")
        text.compose("¿Que")
        text.commit("¿Qué ")
        text.commit("ñandú")
        text.commit(" € ÜÁ 😀!")
        text.press(RemoteKey.ENTER)
        assertEquals("¿Qué ñandú € ÜÁ 😀!", typed.readLine())
    }
}
