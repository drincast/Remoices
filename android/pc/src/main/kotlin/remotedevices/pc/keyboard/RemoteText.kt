package remotedevices.pc.keyboard

import remotedevices.link.messages.HeldKeys
import remotedevices.link.messages.RemoteKey
import remotedevices.pc.PcInput
import java.text.Normalizer

/**
 * Lleva al PC lo que escribe el teclado del móvil. Muchos teclados corrigen la palabra mientras se escribe: aquí se borra
 * en el PC solo lo que cambió y se escribe lo nuevo. No guarda más que la palabra a medias.
 *
 * @param restart El teclado debe olvidar la palabra a medias: lo pulsado fue una orden y no texto.
 */
class RemoteText(private val input: PcInput, private val modifiers: ModifierKeys, private val restart: () -> Unit) {
    private var composing = ""

    /** La palabra a medias es ahora esta. */
    fun compose(text: String) {
        val wanted = Normalizer.normalize(text, Normalizer.Form.NFC)
        if (command(wanted)) return
        val same = composing.commonPrefixWith(wanted).length
        repeat(composing.codePointCount(same, composing.length)) { input.tap(RemoteKey.BACKSPACE) }
        write(wanted.substring(same))
        composing = wanted
    }

    /** El teclado da por bueno este texto en lugar de la palabra a medias. */
    fun commit(text: String) {
        compose(text)
        finish()
    }

    /** La palabra a medias se queda como está. */
    fun finish() {
        composing = ""
    }

    /** Borra signos a los lados de la palabra a medias. */
    fun delete(before: Int, after: Int) {
        finish()
        repeat(before.coerceIn(0, MOST_DELETED)) { input.tap(RemoteKey.BACKSPACE) }
        repeat(after.coerceIn(0, MOST_DELETED)) { input.tap(RemoteKey.DELETE) }
    }

    /** Una tecla que no escribe, con las que estén puestas y las que se mantengan en un teclado de verdad. */
    fun press(key: RemoteKey, held: Int = HeldKeys.NONE) {
        finish()
        input.tap(key, held or modifiers.use())
    }

    /** Una orden como Ctrl+C. */
    fun press(sign: Char, held: Int) {
        finish()
        input.tap(sign.lowercaseChar(), held or modifiers.use())
        restart()
    }

    /** Con Ctrl, Alt o Windows puestos, una letra es una orden como Ctrl+C. */
    private fun command(wanted: String): Boolean {
        if (modifiers.held and HeldKeys.SHIFT.inv() == HeldKeys.NONE) return false
        val sign = wanted.getOrNull(composing.commonPrefixWith(wanted).length) ?: return false
        if (sign.isSurrogate() || sign.isISOControl()) return false
        press(sign, HeldKeys.NONE)
        return true
    }

    private fun write(text: String) {
        val wanted = if (modifiers.held and HeldKeys.SHIFT != 0 && text.isNotEmpty()) {
            modifiers.use()
            text.uppercase()
        } else {
            text
        }
        wanted.split('\n').forEachIndexed { index, line ->
            if (index > 0) input.tap(RemoteKey.ENTER)
            input.type(line)
        }
    }

    private companion object {
        /** Un teclado que pida borrar más que esto de una vez se equivocó. */
        const val MOST_DELETED = 200
    }
}
