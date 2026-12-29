package remoices.mobile.remote

import android.content.res.ColorStateList
import android.view.LayoutInflater
import android.view.ViewGroup
import android.widget.Button
import remoices.link.messages.HeldKeys
import remoices.link.messages.RemoteKey
import remoices.mobile.R
import remoices.pc.keyboard.ModifierKeys
import remoices.pc.keyboard.RemoteText

/** Las teclas que el teclado de un móvil no tiene. */
internal class KeyBar(private val bar: ViewGroup, private val modifiers: ModifierKeys) {
    private val held = listOf(
        HeldKeys.CONTROL to R.string.key_control,
        HeldKeys.ALT to R.string.key_alt,
        HeldKeys.SHIFT to R.string.key_shift,
    ).map { (key, name) ->
        key to add(bar.context.getString(name)).apply { setOnClickListener { modifiers.touch(key) } }
    }

    private val marked: List<Pair<Int, Button>>

    /** A dónde van. Nada si no hay conexión. */
    var text: RemoteText? = null

    init {
        // Sola abre el menú de inicio. Dejándola pulsada se queda puesta, para combinarla.
        val windows = add(bar.context.getString(R.string.key_windows))
        windows.setOnClickListener { text?.press(RemoteKey.META_LEFT) }
        windows.setOnLongClickListener {
            modifiers.touch(HeldKeys.META)
            true
        }
        for ((key, name) in KEYS) addKey(bar.context.getString(name), key)
        for (number in 1..12) addKey("F$number", RemoteKey.valueOf("F$number"))
        marked = held + (HeldKeys.META to windows)
        refresh()
    }

    /** Marca las que están puestas: de un color las de una sola vez, y de otro las fijas. */
    fun refresh() {
        for ((key, button) in marked) {
            val isOn = modifiers.held and key != 0
            // Sin ningún color la tecla quedaría blanca, con las letras también blancas.
            val color = when {
                !isOn -> R.color.key_plain
                modifiers.isLocked(key) -> R.color.key_locked
                else -> R.color.key_once
            }
            button.backgroundTintList = ColorStateList.valueOf(bar.context.getColor(color))
            button.isSelected = isOn
        }
    }

    private fun addKey(name: String, key: RemoteKey) = add(name).setOnClickListener { text?.press(key) }

    private fun add(name: String): Button {
        val button = LayoutInflater.from(bar.context).inflate(R.layout.key, bar, false) as Button
        button.text = name
        bar.addView(button)
        return button
    }

    private companion object {
        val KEYS = listOf(
            RemoteKey.ESCAPE to R.string.key_escape,
            RemoteKey.TAB to R.string.key_tab,
            RemoteKey.LEFT to R.string.key_left,
            RemoteKey.UP to R.string.key_up,
            RemoteKey.DOWN to R.string.key_down,
            RemoteKey.RIGHT to R.string.key_right,
            RemoteKey.DELETE to R.string.key_delete,
            RemoteKey.HOME to R.string.key_home,
            RemoteKey.END to R.string.key_end,
            RemoteKey.PAGE_UP to R.string.key_page_up,
            RemoteKey.PAGE_DOWN to R.string.key_page_down,
        )
    }
}
