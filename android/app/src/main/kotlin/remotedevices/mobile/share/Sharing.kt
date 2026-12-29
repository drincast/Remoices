package remotedevices.mobile.share

import android.os.SystemClock
import remotedevices.link.pairing.PairingWindow
import remotedevices.phone.PhoneHost

/** Cómo va el compartir la pantalla. Se usa desde el hilo de la vista. */
class Sharing {
    /** El reloj sigue contando con el móvil dormido, para que el código no dure más de lo que dice. */
    val pairing = PairingWindow(SystemClock::elapsedRealtime)

    /** Existe mientras se comparte. */
    var host: PhoneHost? = null
        private set

    /** Por qué no se pudo compartir la última vez, como texto de la app. */
    var problem: Int? = null
        private set

    /** Quien muestra esto en pantalla. */
    var onChanged: () -> Unit = {}

    fun begin(host: PhoneHost) = change(host, null)

    fun end() = change(null, problem)

    fun fail(problem: Int) = change(null, problem)

    private fun change(host: PhoneHost?, problem: Int?) {
        if (host == null) pairing.close()
        this.host = host
        this.problem = problem
        onChanged()
    }
}
