package remotedevices.mobile.ui

import android.os.Handler
import android.os.Looper
import java.util.concurrent.Executors

/** Trabajo que espera a la red o al disco, fuera del hilo de la vista. */
object Background {
    private val threads = Executors.newCachedThreadPool { Thread(it, "Background").apply { isDaemon = true } }

    val main = Handler(Looper.getMainLooper())

    /** @param done Recibe el resultado en el hilo de la vista. */
    fun <T> run(work: () -> T, done: (Result<T>) -> Unit) = threads.execute {
        val result = runCatching(work)
        main.post { done(result) }
    }
}
