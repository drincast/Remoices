package remotedevices.mobile.share

import android.accessibilityservice.AccessibilityService
import android.annotation.TargetApi
import android.os.Build
import android.os.SystemClock
import android.view.KeyEvent
import remotedevices.link.messages.HeldKeys
import remotedevices.link.messages.RemoteKey

/**
 * Escribe en la app que está delante. Android lo permite desde la versión 13. Sin un cuadro de texto elegido no pasa nada,
 * igual que con un teclado de verdad.
 */
@TargetApi(Build.VERSION_CODES.TIRAMISU)
internal class PhoneKeyboard(service: AccessibilityService) {
    private val target = service.inputMethod?.currentInputConnection

    fun type(text: String) {
        target?.commitText(text, 1, null)
    }

    /** Pulsa y suelta. Una tecla que en un móvil no hace nada, no hace nada. @param held Marcas de [HeldKeys]. */
    fun press(key: RemoteKey, held: Int) {
        press(KEYS[key] ?: return, held)
    }

    /** La tecla de un atajo, como la C de Ctrl+C. */
    fun press(character: Char, held: Int) = when (val small = character.lowercaseChar()) {
        in 'a'..'z' -> press(KeyEvent.KEYCODE_A + (small - 'a'), held)
        in '0'..'9' -> press(KeyEvent.KEYCODE_0 + (small - '0'), held)
        else -> Unit
    }

    private fun press(code: Int, held: Int) {
        val now = SystemClock.uptimeMillis()
        val meta = HELD.fold(0) { all, (mark, flags) -> if (held and mark != 0) all or flags else all }
        for (action in intArrayOf(KeyEvent.ACTION_DOWN, KeyEvent.ACTION_UP)) {
            target?.sendKeyEvent(KeyEvent(now, now, action, code, 0, meta))
        }
    }

    private companion object {
        val HELD = listOf(
            HeldKeys.SHIFT to (KeyEvent.META_SHIFT_ON or KeyEvent.META_SHIFT_LEFT_ON),
            HeldKeys.CONTROL to (KeyEvent.META_CTRL_ON or KeyEvent.META_CTRL_LEFT_ON),
            HeldKeys.ALT to (KeyEvent.META_ALT_ON or KeyEvent.META_ALT_LEFT_ON),
            HeldKeys.META to (KeyEvent.META_META_ON or KeyEvent.META_META_LEFT_ON),
        )

        val KEYS = mapOf(
            RemoteKey.ENTER to KeyEvent.KEYCODE_ENTER,
            RemoteKey.BACKSPACE to KeyEvent.KEYCODE_DEL,
            RemoteKey.TAB to KeyEvent.KEYCODE_TAB,
            RemoteKey.DELETE to KeyEvent.KEYCODE_FORWARD_DEL,
            RemoteKey.HOME to KeyEvent.KEYCODE_MOVE_HOME,
            RemoteKey.END to KeyEvent.KEYCODE_MOVE_END,
            RemoteKey.PAGE_UP to KeyEvent.KEYCODE_PAGE_UP,
            RemoteKey.PAGE_DOWN to KeyEvent.KEYCODE_PAGE_DOWN,
            RemoteKey.LEFT to KeyEvent.KEYCODE_DPAD_LEFT,
            RemoteKey.UP to KeyEvent.KEYCODE_DPAD_UP,
            RemoteKey.RIGHT to KeyEvent.KEYCODE_DPAD_RIGHT,
            RemoteKey.DOWN to KeyEvent.KEYCODE_DPAD_DOWN,
        )
    }
}
