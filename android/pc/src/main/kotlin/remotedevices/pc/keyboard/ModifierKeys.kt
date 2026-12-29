package remotedevices.pc.keyboard

import remotedevices.link.messages.HeldKeys

/**
 * Ctrl, Alt, Mayús y Windows en una pantalla, donde no se puede mantener una tecla con otro dedo. Un toque vale para lo
 * siguiente que se haga; dos, hasta que se vuelva a tocar.
 */
class ModifierKeys(private val changed: () -> Unit = {}) {
    private var once = HeldKeys.NONE
    private var locked = HeldKeys.NONE

    /** Las que están puestas, de [HeldKeys]. */
    val held: Int get() = once or locked

    fun isLocked(key: Int): Boolean = locked and key != 0

    fun touch(key: Int) {
        when {
            isLocked(key) -> locked = locked and key.inv()
            once and key != 0 -> {
                once = once and key.inv()
                locked = locked or key
            }
            else -> once = once or key
        }
        changed()
    }

    /** Ya se hizo algo con ellas. */
    fun use(): Int {
        val used = held
        if (once != HeldKeys.NONE) {
            once = HeldKeys.NONE
            changed()
        }
        return used
    }

    fun clear() {
        once = HeldKeys.NONE
        locked = HeldKeys.NONE
        changed()
    }
}
