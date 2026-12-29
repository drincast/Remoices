package remotedevices.link.transport

/** Reloj de este equipo para medir retrasos, en pasos de 100 ns como los que viajan en los mensajes. */
object LinkClock {
    const val TICKS_PER_MILLISECOND = 10_000L

    val ticks: Long get() = System.nanoTime() / 100
}

/** Puerto TCP de RemoteDevices. */
const val DEFAULT_PORT = 47_821
