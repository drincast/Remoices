package remotedevices.mobile.remote

import android.view.KeyCharacterMap
import android.view.KeyEvent
import remotedevices.link.messages.HeldKeys
import remotedevices.link.messages.RemoteKey
import remotedevices.pc.PcInput
import remotedevices.pc.keyboard.RemoteText

/** Las teclas de un teclado conectado al móvil, y las que el de la pantalla manda como teclas y no como texto. */
class PcKeys(private val input: PcInput, val text: RemoteText) {
    // El acento que se pulsó y espera a su letra.
    private var accent = 0

    /** Si la tecla va al PC. Las del propio móvil, como Atrás o el volumen, no. */
    fun knows(event: KeyEvent): Boolean = event.keyCode in KEYS || event.unicodeChar != 0

    fun press(event: KeyEvent): Boolean {
        val held = held(event)
        val key = KEYS[event.keyCode]
        when {
            key != null -> text.press(key, held)
            // AltGr escribe signos como @, y ya vienen resueltos. Los demás son órdenes.
            held and HeldKeys.SHIFT.inv() != 0 && !event.isAltGr -> {
                val sign = event.getUnicodeChar(0)
                if (sign == 0 || sign and KeyCharacterMap.COMBINING_ACCENT != 0) return false
                text.press(sign.toChar(), held)
            }
            event.unicodeChar != 0 -> type(event.unicodeChar)
            else -> return false
        }
        return true
    }

    private fun type(sign: Int) {
        if (sign and KeyCharacterMap.COMBINING_ACCENT != 0) {
            accent = sign and KeyCharacterMap.COMBINING_ACCENT_MASK
            return
        }
        val joined = if (accent != 0) KeyCharacterMap.getDeadChar(accent, sign) else sign
        accent = 0
        text.finish()
        input.type(String(Character.toChars(if (joined != 0) joined else sign)))
    }

    private val KeyEvent.isAltGr get() = metaState and KeyEvent.META_ALT_RIGHT_ON != 0 && !isCtrlPressed && unicodeChar != 0

    private fun held(event: KeyEvent): Int =
        (if (event.isShiftPressed) HeldKeys.SHIFT else 0) or
            (if (event.isCtrlPressed) HeldKeys.CONTROL else 0) or
            (if (event.isAltPressed) HeldKeys.ALT else 0) or
            (if (event.isMetaPressed) HeldKeys.META else 0)

    private companion object {
        val KEYS = mapOf(
            KeyEvent.KEYCODE_ENTER to RemoteKey.ENTER,
            KeyEvent.KEYCODE_NUMPAD_ENTER to RemoteKey.ENTER,
            KeyEvent.KEYCODE_ESCAPE to RemoteKey.ESCAPE,
            KeyEvent.KEYCODE_DEL to RemoteKey.BACKSPACE,
            KeyEvent.KEYCODE_TAB to RemoteKey.TAB,
            KeyEvent.KEYCODE_INSERT to RemoteKey.INSERT,
            KeyEvent.KEYCODE_FORWARD_DEL to RemoteKey.DELETE,
            KeyEvent.KEYCODE_MOVE_HOME to RemoteKey.HOME,
            KeyEvent.KEYCODE_MOVE_END to RemoteKey.END,
            KeyEvent.KEYCODE_PAGE_UP to RemoteKey.PAGE_UP,
            KeyEvent.KEYCODE_PAGE_DOWN to RemoteKey.PAGE_DOWN,
            KeyEvent.KEYCODE_DPAD_LEFT to RemoteKey.LEFT,
            KeyEvent.KEYCODE_DPAD_UP to RemoteKey.UP,
            KeyEvent.KEYCODE_DPAD_RIGHT to RemoteKey.RIGHT,
            KeyEvent.KEYCODE_DPAD_DOWN to RemoteKey.DOWN,
            KeyEvent.KEYCODE_SYSRQ to RemoteKey.PRINT_SCREEN,
            KeyEvent.KEYCODE_BREAK to RemoteKey.PAUSE,
            KeyEvent.KEYCODE_MENU to RemoteKey.MENU,
        ) + (KeyEvent.KEYCODE_F1..KeyEvent.KEYCODE_F12).zip(RemoteKey.F1..RemoteKey.F12)
    }
}

private operator fun RemoteKey.rangeTo(last: RemoteKey) = RemoteKey.entries.subList(ordinal, last.ordinal + 1)
