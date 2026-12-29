package remotedevices.mobile.remote

import android.view.Surface
import remotedevices.mobile.ui.Background
import remotedevices.pc.PcScreen
import java.io.IOException
import java.util.concurrent.locks.ReentrantLock
import kotlin.concurrent.thread
import kotlin.concurrent.withLock

/**
 * Pasa el video del PC al decodificador, en un hilo suyo, hasta que se corte la conexión.
 *
 * @param sized Tamaño de las imágenes, al empezar y cada vez que cambie. En el hilo de la vista.
 * @param failed El móvil no pudo decodificar. En el hilo de la vista.
 */
internal class VideoPlayer(
    private val screen: PcScreen,
    private val surface: Surface,
    private val sized: (Int, Int) -> Unit,
    private val failed: () -> Unit,
) {
    fun start() {
        // La superficie es la misma al volver a conectar: hay que esperar a que la suelte el anterior.
        thread(name = "Video", isDaemon = true) { TURN.withLock(::play) }
    }

    private fun play() {
        var decoder: VideoDecoder? = null
        try {
            while (true) {
                val frame = screen.nextFrame() ?: break
                if (decoder?.fits(frame) != true) {
                    if (!frame.isKeyFrame) continue // sin una imagen completa no se puede empezar
                    decoder?.close()
                    decoder = null
                    decoder = VideoDecoder(surface, frame.width, frame.height)
                    Background.main.post { sized(frame.width, frame.height) }
                }
                decoder.decode(frame)
            }
        } catch (_: IllegalStateException) {
            Background.main.post(failed)
        } catch (_: IllegalArgumentException) {
            Background.main.post(failed)
        } catch (_: IOException) {
            Background.main.post(failed)
        } finally {
            decoder?.close()
            surface.release()
        }
    }

    private companion object {
        val TURN = ReentrantLock()
    }
}
