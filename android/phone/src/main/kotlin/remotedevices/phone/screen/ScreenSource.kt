package remotedevices.phone.screen

import remotedevices.link.messages.ScreenInfo
import remotedevices.link.messages.ScreenState
import remotedevices.link.messages.Slice
import java.io.Closeable

/** La pantalla de este móvil. */
interface ScreenSource {
    /** Cómo es ahora mismo. Cambia al girar el móvil. */
    val screen: ScreenInfo

    /** @throws ScreenUnavailableException No se puede ver. */
    fun open(halfSize: Boolean): ScreenCapture
}

/** La pantalla mientras alguien la ve. La usa un solo hilo. */
interface ScreenCapture : Closeable {
    val width: Int
    val height: Int

    /**
     * Espera a que cambie la pantalla y comprime lo más nuevo.
     *
     * @param qp De 24, la mejor calidad, a 39.
     * @param limit Cuánto esperar, en milisegundos.
     * @return Nada si no cambió, o si el codificador todavía no terminó.
     * @throws ScreenChangedException Hay que abrirla otra vez, porque tiene otro tamaño.
     * @throws ScreenUnavailableException Dejó de poderse ver.
     */
    fun next(qp: Int, limit: Long): EncodedPicture?

    /** Comprime otra vez lo último, aunque no haya cambiado. */
    fun again(qp: Int): EncodedPicture?
}

/** @property time Hora de la captura en [remotedevices.link.transport.LinkClock]. Nunca se repite. */
class EncodedPicture(val isKeyFrame: Boolean, val time: Long, val data: Slice)

class ScreenChangedException : Exception("La pantalla cambió de tamaño.")

class ScreenUnavailableException(val state: ScreenState, cause: Throwable? = null) : Exception("No se puede ver la pantalla.", cause)
