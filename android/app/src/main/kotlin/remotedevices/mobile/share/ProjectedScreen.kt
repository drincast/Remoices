package remotedevices.mobile.share

import android.content.Context
import android.graphics.SurfaceTexture
import android.hardware.display.DisplayManager
import android.hardware.display.VirtualDisplay
import android.media.projection.MediaProjection
import android.os.Handler
import android.os.HandlerThread
import android.util.DisplayMetrics
import android.util.Size
import android.view.Display
import android.view.Surface
import remotedevices.link.messages.ScreenInfo
import remotedevices.link.messages.ScreenState
import remotedevices.link.transport.LinkClock
import remotedevices.mobile.R
import remotedevices.phone.screen.EncodedPicture
import remotedevices.phone.screen.ScreenCapture
import remotedevices.phone.screen.ScreenChangedException
import remotedevices.phone.screen.ScreenSource
import remotedevices.phone.screen.ScreenUnavailableException
import java.io.Closeable
import java.io.IOException
import java.util.concurrent.Semaphore
import java.util.concurrent.TimeUnit

/**
 * La pantalla de este móvil, con el permiso que dio la persona. Ese permiso solo deja crear una pantalla virtual, así que la
 * misma sirve para todas las conexiones. Mientras nadie mira no tiene dónde pintar, y no gasta nada.
 */
internal class ProjectedScreen(context: Context, projection: MediaProjection) : ScreenSource, Closeable {
    private val name = context.getString(R.string.share_screen_name)
    private val displays = context.getSystemService(DisplayManager::class.java)
    private val display = displays.getDisplay(Display.DEFAULT_DISPLAY)
    private val thread = HandlerThread("Screen").apply { start() }
    private val handler = Handler(thread.looper)

    /** Sube cada vez que hay algo que mirar: otra imagen u otro tamaño. */
    private val news = Semaphore(0)

    /** Tamaño real de la pantalla, girada como esté ahora. */
    @Volatile
    var size: Size = measure()
        private set

    // Cada conexión la usa desde su propio hilo, y por eso nace sin ninguno.
    private val texture = SurfaceTexture(false).apply { setOnFrameAvailableListener({ news.release() }, handler) }
    private val surface = Surface(texture)

    private val virtual: VirtualDisplay = checkNotNull(
        projection.createVirtualDisplay(
            "RemoteDevices",
            size.width,
            size.height,
            density(),
            DisplayManager.VIRTUAL_DISPLAY_FLAG_AUTO_MIRROR,
            null,
            null,
            handler,
        ),
    )

    private val turned = object : DisplayManager.DisplayListener {
        override fun onDisplayAdded(displayId: Int) = Unit

        override fun onDisplayRemoved(displayId: Int) = Unit

        override fun onDisplayChanged(displayId: Int) {
            val now = measure()
            if (displayId == Display.DEFAULT_DISPLAY && now != size) {
                size = now
                news.release()
            }
        }
    }

    init {
        displays.registerDisplayListener(turned, handler)
    }

    override val screen get() = size.let { ScreenInfo("phone", name, it.width, it.height, true) }

    override fun open(halfSize: Boolean): ScreenCapture = try {
        Capture(size, halfSize)
    } catch (error: IOException) {
        throw ScreenUnavailableException(ScreenState.FAILED, error)
    }

    override fun close() {
        displays.unregisterDisplayListener(turned)
        virtual.release()
        surface.release()
        texture.release()
        thread.quitSafely()
    }

    @Suppress("DEPRECATION") // Lo que lo reemplaza necesita una ventana, y un servicio no tiene.
    private fun metrics() = DisplayMetrics().also(display::getRealMetrics)

    private fun measure() = metrics().let { Size(it.widthPixels, it.heightPixels) }

    private fun density() = metrics().densityDpi

    private inner class Capture(private val opened: Size, halfSize: Boolean) : ScreenCapture {
        private val encoder = VideoEncoder(opened, halfSize)
        private val painter = try {
            ScreenPainter(encoder.input, texture)
        } catch (error: RuntimeException) {
            encoder.close()
            throw error
        }

        /** Imágenes pintadas que el codificador aún no devuelve, y cuántas veces se le ha insistido. */
        private var late = 0
        private var pushes = 0

        override val width = encoder.width
        override val height = encoder.height

        init {
            news.drainPermits()
            texture.setDefaultBufferSize(width, height)
            virtual.resize(width, height, density())
            virtual.surface = surface
        }

        override fun next(qp: Int, limit: Long): EncodedPicture? {
            val isLate = late > 0 && pushes < MOST_PUSHES
            val isNew = news.tryAcquire(if (isLate) PUSH_AFTER else limit, TimeUnit.MILLISECONDS)
            if (size != opened) throw ScreenChangedException()
            if (isNew) {
                news.drainPermits()
                painter.update()
                pushes = 0
            } else {
                // Hay codificadores que se guardan la última imagen hasta que llega otra: se le da la misma otra vez.
                if (!isLate) return null
                read(0)?.let { return it }
                pushes++
            }
            return paint(qp)
        }

        override fun again(qp: Int): EncodedPicture? = paint(qp)

        override fun close() {
            virtual.surface = null
            painter.close()
            encoder.close()
        }

        private fun paint(qp: Int): EncodedPicture? {
            encoder.setQuality(qp)
            painter.paint(LinkClock.ticks * NANOSECONDS_PER_TICK)
            late++
            return read(ENCODING_TIME)
        }

        private fun read(limit: Long): EncodedPicture? = encoder.read(limit)?.also { late-- }
    }

    private companion object {
        const val NANOSECONDS_PER_TICK = 100L

        // En milisegundos.
        const val ENCODING_TIME = 60L
        const val PUSH_AFTER = 20L

        const val MOST_PUSHES = 2
    }
}
