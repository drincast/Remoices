package remotedevices.link.messages

/** Un mensaje tal como llegó. El tipo se deja en número: puede ser uno que esta versión no conoce. */
class Message(val type: Int, val payload: ByteArray) {
    fun read() = PayloadReader(payload)

    /** Lee un mensaje entero: si le sobra algo, no vale. */
    inline fun <T> parse(fields: PayloadReader.() -> T): T {
        val reader = read()
        return reader.fields().also { reader.end() }
    }

    /** Comprueba que no traiga nada. */
    fun parseEmpty() = read().end()
}

/** Tipos de mensaje. Son los mismos números que en RemoteDevices.Link, en C#. */
object MessageType {
    const val HELLO = 1
    const val WELCOME = 2
    const val REFUSED = 3
    const val PAIRING_ROUND1 = 4
    const val PAIRING_ROUND2 = 5
    const val PAIRING_CONFIRMATION = 6

    const val PING = 16
    const val PONG = 17
    const val GOODBYE = 18
    const val DEVICE_KIND = 19

    const val SCREEN_LIST = 32
    const val SCREEN_START = 33
    const val SCREEN_STOP = 34
    const val SCREEN_STATE = 35
    const val SCREEN_FRAME = 36
    const val SCREEN_FRAME_SHOWN = 37
    const val CURSOR_SHAPE = 38
    const val CURSOR_POSITION = 39

    const val POINTER_MOVE = 48
    const val POINTER_BUTTON = 49
    const val POINTER_WHEEL = 50
    const val KEY = 51
    const val TEXT = 52
    const val INPUT_RELEASE = 53
    const val INPUT_STATE = 54

    const val CLIPBOARD_SHARE = 64
    const val CLIPBOARD_TEXT = 65
    const val CLIPBOARD_STATE = 66

    const val FILE_OFFER = 80
    const val FILE_CHUNK = 81
    const val FILE_CANCEL = 82
    const val FILE_RECEIVED = 83
    const val FILE_SAVED = 84
    const val FILE_REFUSE = 85
}
