package remotedevices.phone

import remotedevices.link.messages.Message
import java.io.Closeable

/** Una parte de lo que este móvil hace por el visor conectado. Vive lo que dure la conexión. */
interface PhoneFeature : Closeable {
    /** @return Si el mensaje era suyo. Llega en el hilo que lee la red. */
    fun handle(message: Message): Boolean
}

/**
 * Aviso en el móvil mientras alguien está conectado, con un botón para dejar de compartir. Si no se puede mostrar, nadie
 * entra.
 */
interface ConnectionNotice {
    /** @return Si la persona puede verlo. Se llama desde cualquier hilo. */
    fun show(peerName: String): Boolean

    fun hide()
}
