package remotedevices.link.messages

private const val MAXIMUM_TEXT = 256

/**
 * Una pantalla del equipo controlado.
 *
 * @property id Nombre con el que se pide. Solo vale durante la conexión.
 * @property width Ancho en píxeles, o cero si todavía no se sabe. Igual el alto.
 */
data class ScreenInfo(val id: String, val name: String, val width: Int, val height: Int, val isPrimary: Boolean)

/** Las pantallas que hay ahora. Llega al conectar y cada vez que cambian. */
data class ScreenList(val screens: List<ScreenInfo>) {
    fun write(): ByteArray {
        val writer = PayloadWriter().i32(screens.size)
        for (screen in screens) {
            writer.text(screen.id).text(screen.name).i32(screen.width).i32(screen.height).flag(screen.isPrimary)
        }
        return writer.written
    }

    companion object {
        private val COUNT = 0..32
        private val SIDE = 0..32_768

        fun read(message: Message): ScreenList = message.parse {
            ScreenList(List(i32(COUNT)) { ScreenInfo(text(MAXIMUM_TEXT), text(MAXIMUM_TEXT), i32(SIDE), i32(SIDE), flag()) })
        }
    }
}

/**
 * Pide ver una pantalla. Si ya veía otra, la cambia.
 *
 * @property screenId Pantalla, o vacío para la principal.
 * @property halfSize A la mitad de tamaño: gasta menos en los dos equipos y en la red.
 */
data class StartScreen(val screenId: String, val halfSize: Boolean, val framesPerSecond: Int) {
    fun write(): ByteArray = PayloadWriter().text(screenId).flag(halfSize).i32(framesPerSecond).written

    companion object {
        private val RATE = 1..60

        fun read(message: Message): StartScreen = message.parse { StartScreen(text(MAXIMUM_TEXT), flag(), i32(RATE)) }
    }
}

/** Qué pasa con la pantalla cuando no llegan imágenes. */
enum class ScreenState(val code: Int) {
    SHOWING(1),

    /** El otro equipo está preguntando si deja ver la pantalla. */
    ASKING_PERMISSION(2),

    /** Hay una pantalla que ningún programa puede ver: bloqueo o permisos de administrador. */
    PROTECTED(3),

    /** Allí se dijo que no. */
    DENIED(4),

    /** No se pudo ver por otro motivo. */
    FAILED(5),
    ;

    fun write(): ByteArray = PayloadWriter().byte(code).written

    companion object {
        fun read(message: Message): ScreenState = message.parse { oneOf { code -> entries.find { it.code == code } } }
    }
}

/**
 * Una imagen comprimida en H.264.
 *
 * @property isKeyFrame Se puede mostrar sin conocer las anteriores.
 * @property time Hora de la captura en el reloj del equipo controlado. También la identifica.
 */
class ScreenFrame(val isKeyFrame: Boolean, val width: Int, val height: Int, val time: Long, val data: Slice) {
    /** Lo que va delante del video. El video se manda aparte, para no copiarlo. */
    fun writeHeader(): ByteArray = PayloadWriter().flag(isKeyFrame).i32(width).i32(height).i64(time).written

    companion object {
        private val SIDE = 2..16_384

        fun read(message: Message): ScreenFrame = message.parse {
            ScreenFrame(flag(), i32(SIDE), i32(SIDE), i64(), rest()).also { if (it.data.length == 0) throw PayloadReader.malformed() }
        }
    }
}

/** El visor ya mostró la imagen que traía esa hora. */
data class ScreenFrameShown(val time: Long) {
    fun write(): ByteArray = PayloadWriter().i64(time).written

    companion object {
        fun read(message: Message): ScreenFrameShown = message.parse { ScreenFrameShown(i64()) }
    }
}

/** Dibujo del puntero: BGRA con la transparencia ya aplicada a cada color. */
class CursorShape(val width: Int, val height: Int, val hotX: Int, val hotY: Int, val pixels: Slice) {
    companion object {
        private val SIDE = 1..256

        fun read(message: Message): CursorShape = message.parse {
            val width = i32(SIDE)
            val height = i32(SIDE)
            CursorShape(width, height, i32(0 until width), i32(0 until height), rest())
                .also { if (it.pixels.length != width * height * 4) throw PayloadReader.malformed() }
        }
    }
}

/** Dónde está el puntero, contado desde la esquina de la pantalla que se ve y en sus píxeles. */
data class CursorPosition(val isVisible: Boolean, val x: Int, val y: Int, val screenWidth: Int, val screenHeight: Int) {
    companion object {
        private val SIDE = 1..32_767

        fun read(message: Message): CursorPosition = message.parse { CursorPosition(flag(), i32(), i32(), i32(SIDE), i32(SIDE)) }
    }
}
