package remotedevices.mobile.share

import android.accessibilityservice.AccessibilityService
import android.content.Intent
import android.view.accessibility.AccessibilityEvent
import java.util.concurrent.CopyOnWriteArraySet

/**
 * El permiso que la persona enciende a mano para que manejen este móvil. Solo sirve para tocar y escribir: no pide leer lo
 * que hay en la pantalla ni enterarse de lo que pasa en otras apps, y sin compartir la pantalla no hace nada.
 */
class HandsService : AccessibilityService() {
    override fun onServiceConnected() = change(this)

    override fun onAccessibilityEvent(event: AccessibilityEvent) = Unit

    override fun onInterrupt() = Unit

    override fun onUnbind(intent: Intent): Boolean {
        change(null)
        return super.onUnbind(intent)
    }

    override fun onDestroy() {
        change(null)
        super.onDestroy()
    }

    companion object {
        /** Quien quiere saber cuándo se enciende o se apaga. Se le avisa en el hilo de la vista. */
        val watchers = CopyOnWriteArraySet<() -> Unit>()

        /** Existe mientras esté encendido. */
        @Volatile
        var current: HandsService? = null
            private set

        val isOn: Boolean get() = current != null

        private fun change(service: HandsService?) {
            if (current === service) return
            current = service
            watchers.forEach { it() }
        }
    }
}
