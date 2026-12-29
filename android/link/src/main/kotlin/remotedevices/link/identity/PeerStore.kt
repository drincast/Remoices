package remotedevices.link.identity

import remotedevices.link.LinkException
import remotedevices.link.messages.PayloadReader
import remotedevices.link.messages.PayloadWriter
import java.io.File
import java.io.FileOutputStream
import java.io.IOException

/**
 * Un equipo en el que se confía.
 *
 * @property id Huella de su clave.
 * @property name Nombre que dio al emparejarse. Solo sirve para mostrarlo.
 * @property address Dirección donde se encontró, en el lado que se conecta. Vacía en el otro.
 * @property pairedAt Cuándo, en milisegundos desde 1970.
 */
data class TrustedPeer(val id: PeerId, val name: String, val address: String, val pairedAt: Long)

/**
 * Equipos emparejados, en un archivo privado de la app. Si está dañado no se confía en nadie y se avisa: es preferible
 * volver a emparejar que hablar con quien no toca.
 */
class PeerStore(private val file: File) {
    private var peers: List<TrustedPeer>

    /** El archivo existía pero no se pudo leer. */
    val isDamaged: Boolean

    init {
        val saved = if (file.exists()) read() else emptyList()
        isDamaged = saved == null
        peers = saved.orEmpty()
    }

    val all: List<TrustedPeer> @Synchronized get() = peers

    @Synchronized
    fun find(id: PeerId): TrustedPeer? = peers.find { it.id == id }

    /** Agrega un equipo, o actualiza sus datos si ya estaba. */
    @Synchronized
    fun trust(peer: TrustedPeer) = save(peers.filter { it.id != peer.id } + peer)

    @Synchronized
    fun forget(id: PeerId) = save(peers.filter { it.id != id })

    /** Primero el disco: si no se puede guardar, tampoco cambia lo que está en uso. */
    private fun save(next: List<TrustedPeer>) {
        val writer = PayloadWriter().i32(FORMAT).i32(next.size)
        for (peer in next) writer.text(peer.id.value).text(peer.name).text(peer.address).i64(peer.pairedAt)
        AtomicFile.write(file, writer.written)
        peers = next
    }

    private fun read(): List<TrustedPeer>? = try {
        val reader = PayloadReader(file.readBytes())
        reader.i32(FORMAT..FORMAT)
        val saved = List(reader.i32(0..MOST)) {
            TrustedPeer(PeerId.parse(reader.text(TEXT)) ?: throw PayloadReader.malformed(), reader.text(TEXT), reader.text(TEXT), reader.i64())
        }
        reader.end()
        saved
    } catch (_: LinkException) {
        null
    } catch (_: IOException) {
        null
    }

    private companion object {
        const val FORMAT = 1
        const val MOST = 10_000
        const val TEXT = 1024
    }
}

/** Escribe un archivo entero o no lo toca: un corte a la mitad no deja uno a medias. */
object AtomicFile {
    fun write(file: File, content: ByteArray) {
        file.parentFile?.mkdirs()
        val next = File(file.path + ".new")
        FileOutputStream(next).use {
            it.write(content)
            it.fd.sync()
        }
        if (!next.renameTo(file)) {
            next.delete()
            throw IOException("No se pudo guardar ${file.name}.")
        }
    }
}
