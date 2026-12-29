package remotedevices.mobile.share

import android.accessibilityservice.AccessibilityService
import android.accessibilityservice.GestureDescription
import android.accessibilityservice.GestureDescription.StrokeDescription
import android.graphics.Path
import android.os.Build
import android.util.Size
import remotedevices.link.messages.InputState
import remotedevices.link.messages.PointerPlace
import remotedevices.link.messages.RemoteKey
import remotedevices.mobile.ui.Background
import remotedevices.phone.input.PhoneButton
import remotedevices.phone.input.PhoneHands
import remotedevices.phone.input.Spot
import remotedevices.phone.input.Stroke

/**
 * Toca y escribe en este móvil con [HandsService]. Hay una por conexión.
 *
 * @param size Tamaño de la pantalla ahora mismo.
 */
internal class AccessibilityHands(private val size: () -> Size) : PhoneHands {
    // Lo último que se dibujó, para que el trozo siguiente lo continúe sin levantar el dedo.
    private var last: StrokeDescription? = null

    override val state: InputState get() = if (HandsService.isOn) InputState.READY else InputState.VIEW_ONLY

    /** Solo hay una por conexión, y al terminar queda una que no hace nada. */
    @Volatile
    override var onStateChanged: () -> Unit = {}
        set(value) {
            HandsService.watchers -= field
            field = value
            HandsService.watchers += value
        }

    override fun draw(stroke: Stroke, done: (Boolean) -> Unit): Boolean {
        val service = HandsService.current ?: return false
        val path = path(stroke.spots)
        val before = last
        val drawn = if (stroke.isFirst || before == null) {
            StrokeDescription(path, stroke.delay, stroke.duration, !stroke.isLast)
        } else {
            before.continueStroke(path, stroke.delay, stroke.duration, !stroke.isLast)
        }
        last = drawn.takeIf { !stroke.isLast }
        return service.dispatchGesture(
            GestureDescription.Builder().addStroke(drawn).build(),
            object : AccessibilityService.GestureResultCallback() {
                override fun onCompleted(gesture: GestureDescription) = done(true)

                override fun onCancelled(gesture: GestureDescription) = done(false)
            },
            Background.main,
        )
    }

    override fun press(button: PhoneButton): Boolean = HandsService.current?.performGlobalAction(
        when (button) {
            PhoneButton.BACK -> AccessibilityService.GLOBAL_ACTION_BACK
            PhoneButton.HOME -> AccessibilityService.GLOBAL_ACTION_HOME
            PhoneButton.RECENTS -> AccessibilityService.GLOBAL_ACTION_RECENTS
        },
    ) ?: false

    override fun press(key: RemoteKey, held: Int): Boolean = write { it.press(key, held) }

    override fun press(character: Char, held: Int): Boolean = write { it.press(character, held) }

    override fun type(text: String): Boolean = write { it.type(text) }

    private inline fun write(action: (PhoneKeyboard) -> Unit): Boolean {
        val service = HandsService.current
        if (service == null || Build.VERSION.SDK_INT < Build.VERSION_CODES.TIRAMISU) return false
        action(PhoneKeyboard(service))
        return true
    }

    private fun path(spots: List<Spot>) = Path().apply {
        val area = size()
        fun Spot.x() = x.toFloat() * (area.width - 1) / PointerPlace.MAXIMUM
        fun Spot.y() = y.toFloat() * (area.height - 1) / PointerPlace.MAXIMUM

        val start = spots.first()
        moveTo(start.x(), start.y())
        // Con un solo punto se vuelve a él mismo: un recorrido vacío no se acepta.
        for (spot in if (spots.size > 1) spots.drop(1) else spots) lineTo(spot.x(), spot.y())
    }
}
