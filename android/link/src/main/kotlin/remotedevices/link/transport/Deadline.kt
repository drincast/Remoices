package remotedevices.link.transport

import java.io.Closeable
import java.util.concurrent.Executors
import java.util.concurrent.ScheduledFuture
import java.util.concurrent.TimeUnit

/** Corta algo que bloquea un hilo si no termina a tiempo. Cerrarlo antes quita el límite. */
class Deadline private constructor(private val pending: ScheduledFuture<*>) : Closeable {
    override fun close() {
        pending.cancel(false)
    }

    companion object {
        private val timer = Executors.newSingleThreadScheduledExecutor { work ->
            Thread(work, "Link deadline").apply { isDaemon = true }
        }

        fun closing(what: Closeable, milliseconds: Long) =
            Deadline(timer.schedule({ closeQuietly(what) }, milliseconds, TimeUnit.MILLISECONDS))
    }
}
