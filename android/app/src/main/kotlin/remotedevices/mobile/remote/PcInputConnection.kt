package remotedevices.mobile.remote

import android.view.KeyEvent
import android.view.View
import android.view.inputmethod.BaseInputConnection
import remotedevices.link.messages.RemoteKey

/**
 * Lo que el teclado del móvil cree que es un cuadro de texto. La clase de Android lleva la cuenta de la palabra a medias, y
 * aquí se manda al PC. Lo que ya se escribió se olvida en el momento.
 */
internal class PcInputConnection(view: View, private val keys: PcKeys) : BaseInputConnection(view, true) {
    override fun setComposingText(text: CharSequence, cursor: Int): Boolean {
        keys.text.compose(text.toString())
        return super.setComposingText(text, cursor)
    }

    override fun commitText(text: CharSequence, cursor: Int): Boolean {
        keys.text.commit(text.toString())
        return super.commitText(text, cursor).also { forget() }
    }

    override fun finishComposingText(): Boolean {
        keys.text.finish()
        return super.finishComposingText().also { forget() }
    }

    // Lo que ya se escribió no está aquí, y no se puede volver a corregir.
    override fun setComposingRegion(start: Int, end: Int) = true

    override fun deleteSurroundingText(before: Int, after: Int): Boolean {
        keys.text.delete(before, after)
        return true
    }

    override fun deleteSurroundingTextInCodePoints(before: Int, after: Int) = deleteSurroundingText(before, after)

    override fun sendKeyEvent(event: KeyEvent): Boolean {
        if (event.action == KeyEvent.ACTION_DOWN) keys.press(event)
        return true
    }

    override fun performEditorAction(action: Int): Boolean {
        keys.text.press(RemoteKey.ENTER)
        return true
    }

    private fun forget() {
        editable?.clear()
    }
}
