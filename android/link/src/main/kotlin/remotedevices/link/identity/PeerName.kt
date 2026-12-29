package remotedevices.link.identity

/** Nombres que llegan de otro equipo. Se limpian porque se muestran en pantalla. */
object PeerName {
    const val MAXIMUM_BYTES = 256

    private const val MAXIMUM_LENGTH = 48

    private const val UNKNOWN = "Equipo sin nombre"

    fun clean(name: String): String {
        val clean = StringBuilder()
        var index = 0
        while (index < name.length) {
            val point = name.codePointAt(index)
            index += Character.charCount(point)
            if (isInvisible(point)) continue
            if (clean.length + Character.charCount(point) > MAXIMUM_LENGTH) break
            clean.appendCodePoint(point)
        }
        return clean.toString().trim().ifEmpty { UNKNOWN }
    }

    /** Saltos de línea y marcas invisibles, que podrían disfrazar un nombre de otro. */
    private fun isInvisible(point: Int): Boolean = when (Character.getType(point).toByte()) {
        Character.CONTROL, Character.FORMAT, Character.LINE_SEPARATOR, Character.PARAGRAPH_SEPARATOR,
        Character.PRIVATE_USE, Character.UNASSIGNED, Character.SURROGATE,
        -> true
        else -> point == 0xFFFD
    }
}
