package remotedevices.link.messages

enum class PointerButton(val code: Int) {
    LEFT(1),
    RIGHT(2),
    MIDDLE(3),
    BACK(4),
    FORWARD(5),
    ;

    companion object {
        fun find(code: Int): PointerButton? = entries.find { it.code == code }
    }
}

/** Teclas que se mantienen mientras se hace otra cosa. Son marcas que se suman. */
object HeldKeys {
    const val NONE = 0
    const val SHIFT = 1
    const val CONTROL = 2
    const val ALT = 4
    const val META = 8
    const val ALL = SHIFT or CONTROL or ALT or META
}

/** Teclas que no dependen del idioma del teclado. [CHARACTER] es cualquiera que escriba un signo. */
enum class RemoteKey(val code: Int) {
    CHARACTER(0),
    ENTER(1),
    ESCAPE(2),
    BACKSPACE(3),
    TAB(4),
    INSERT(5),
    DELETE(6),
    HOME(7),
    END(8),
    PAGE_UP(9),
    PAGE_DOWN(10),
    LEFT(11),
    UP(12),
    RIGHT(13),
    DOWN(14),
    PRINT_SCREEN(15),
    PAUSE(16),
    MENU(17),
    SHIFT_LEFT(20),
    SHIFT_RIGHT(21),
    CONTROL_LEFT(22),
    CONTROL_RIGHT(23),
    ALT_LEFT(24),
    META_LEFT(25),
    F1(31),
    F2(32),
    F3(33),
    F4(34),
    F5(35),
    F6(36),
    F7(37),
    F8(38),
    F9(39),
    F10(40),
    F11(41),
    F12(42),

    /** Los tres botones de un móvil. Un PC no los tiene. */
    PHONE_BACK(50),
    PHONE_HOME(51),
    PHONE_RECENTS(52),
    ;

    companion object {
        fun find(code: Int): RemoteKey? = entries.find { it.code == code }
    }
}

/** Un punto de una pantalla, en partes de 65535 para que no dependa del tamaño al que se vea. */
data class PointerPlace(val screenId: String, val x: Int, val y: Int) {
    internal fun write(writer: PayloadWriter): PayloadWriter = writer.text(screenId).u16(x).u16(y)

    companion object {
        const val MAXIMUM = 65_535

        internal fun read(reader: PayloadReader) = PointerPlace(reader.text(256), reader.u16(), reader.u16())
    }
}

private fun PayloadReader.held(): Int = byte().also { if (it and HeldKeys.ALL.inv() != 0) throw PayloadReader.malformed() }

/** El ratón se movió. */
data class PointerMove(val place: PointerPlace, val held: Int) {
    fun write(): ByteArray = place.write(PayloadWriter()).byte(held).written

    companion object {
        fun read(message: Message): PointerMove = message.parse { PointerMove(PointerPlace.read(this), held()) }
    }
}

/** Un botón bajó o subió en ese punto. */
data class PointerButtonChange(val place: PointerPlace, val button: PointerButton, val isDown: Boolean, val held: Int) {
    fun write(): ByteArray = place.write(PayloadWriter()).byte(button.code).flag(isDown).byte(held).written

    companion object {
        fun read(message: Message): PointerButtonChange = message.parse {
            PointerButtonChange(PointerPlace.read(this), oneOf(PointerButton::find), flag(), held())
        }
    }
}

/** La rueda giró en ese punto. [right] y [up] van en partes de [STEP]. */
data class PointerWheel(val place: PointerPlace, val right: Int, val up: Int, val held: Int) {
    fun write(): ByteArray = place.write(PayloadWriter()).i32(right).i32(up).byte(held).written

    companion object {
        /** Un paso de una rueda normal. */
        const val STEP = 120

        /** Más de esto en un solo mensaje no lo hace una mano. */
        const val MAXIMUM = STEP * 50

        private val TURN = -MAXIMUM..MAXIMUM

        fun read(message: Message): PointerWheel = message.parse {
            PointerWheel(PointerPlace.read(this), i32(TURN), i32(TURN), held())
        }
    }
}

/**
 * Una tecla bajó o subió.
 *
 * @property character El signo de la tecla sin contar las que se mantienen, o 0 si no es [RemoteKey.CHARACTER].
 * @property held Las demás teclas que se mantienen. Va en cada mensaje para que ninguna quede pegada.
 */
data class KeyChange(val key: RemoteKey, val character: Char, val isDown: Boolean, val held: Int) {
    fun write(): ByteArray = PayloadWriter().byte(key.code).u16(character.code).flag(isDown).byte(held).written

    // Lo que se pulsa no debe acabar en ningún registro.
    override fun toString() = "KeyChange"

    companion object {
        fun read(message: Message): KeyChange = message.parse {
            KeyChange(oneOf(RemoteKey::find), u16().toChar(), flag(), held()).also {
                val valid = if (it.key == RemoteKey.CHARACTER) isWritable(it.character) else it.character.code == 0
                if (!valid) throw PayloadReader.malformed()
            }
        }

        /** Signo que puede ir solo en una tecla. */
        fun isWritable(character: Char): Boolean = !character.isISOControl() && !character.isSurrogate()
    }
}

/** Texto que escribió el teclado, ya con sus acentos. */
data class TypedText(val text: String) {
    fun write(): ByteArray = PayloadWriter().text(text).written

    override fun toString() = "TypedText"

    companion object {
        /** En bytes. Lo largo se pega, no se escribe. */
        const val MAXIMUM_BYTES = 1024

        fun read(message: Message): TypedText = message.parse {
            TypedText(text(MAXIMUM_BYTES)).also { if (it.text.any(Char::isISOControl)) throw PayloadReader.malformed() }
        }
    }
}

/** Si el otro equipo acepta que lo manejen ahora mismo. */
enum class InputState(val code: Int) {
    READY(1),

    /** La ventana activa corre como administrador y el sistema no deja tocarla. */
    ELEVATED(2),

    /** El sistema no aceptó lo que se le mandó. */
    REFUSED(3),

    /** Ese equipo solo deja ver. */
    VIEW_ONLY(4),
    ;

    fun write(): ByteArray = PayloadWriter().byte(code).written

    companion object {
        fun read(message: Message): InputState = message.parse { oneOf { code -> entries.find { it.code == code } } }
    }
}
