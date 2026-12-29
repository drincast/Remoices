package remotedevices.pc.touch

import remotedevices.link.messages.PointerButton
import remotedevices.pc.PcInput
import remotedevices.pc.keyboard.ModifierKeys
import kotlin.math.abs
import kotlin.math.hypot

/** Un dedo que está tocando, en píxeles de la vista. */
data class Finger(val id: Int, val x: Double, val y: Double)

/** Hace algo dentro de un rato, y devuelve cómo dejarlo sin hacer. */
fun interface Later {
    fun run(milliseconds: Long, action: () -> Unit): () -> Unit
}

/**
 * Convierte los dedos en ratón. Se toca directamente lo que se ve:
 *
 * - Un toque es un clic, y dos seguidos un doble clic.
 * - Dejar el dedo quieto y soltar es el clic derecho; dejarlo quieto y moverlo es arrastrar.
 * - Mover un dedo mueve el puntero o, si está acercada, la imagen.
 * - Con dos dedos: un toque es el clic derecho, moverlos juntos gira la rueda y separarlos acerca.
 * - Tres dedos son el botón del medio.
 *
 * Se usa solo desde el hilo de la vista.
 *
 * @param pixels Píxeles de la vista por cada dp, para que las distancias midan lo mismo en cualquier pantalla.
 * @param feel Avisa con una vibración de que ya se puede arrastrar.
 * @param viewChanged Hay que volver a colocar la imagen.
 */
class TouchGestures(
    private val input: PcInput,
    private val viewport: Viewport,
    private val modifiers: ModifierKeys,
    private val pixels: Double,
    private val later: Later,
    private val feel: () -> Unit,
    private val viewChanged: () -> Unit,
) {
    private enum class Doing {
        /** Nadie toca, o los que quedan ya no cuentan. */
        NOTHING,

        /** Los dedos están puestos y aún puede ser cualquier cosa. */
        TOUCHING,

        /** Un dedo quieto el tiempo suficiente para arrastrar. */
        HOLDING,
        DRAGGING,
        POINTING,
        PANNING,
        TURNING,
        ZOOMING,
    }

    private val fingers = LinkedHashMap<Int, Finger>()
    private var doing = Doing.NOTHING
    private var cancelHold = {}
    private var most = 0
    private var startTime = 0L

    // Dónde empezaron los dedos, y dónde estaban la última vez.
    private var start = Point(0.0, 0.0)
    private var last = Point(0.0, 0.0)
    private var startSpan = 0.0
    private var lastSpan = 0.0

    private var tapTime = Long.MIN_VALUE / 2
    private var tapPlace = Point(0.0, 0.0)

    /** @param time En milisegundos, de cualquier reloj que no salte. */
    fun down(finger: Finger, time: Long) {
        if (fingers.isEmpty()) {
            most = 0
            startTime = time
            doing = if (viewport.contains(finger.x, finger.y, EDGE * pixels)) Doing.TOUCHING else Doing.NOTHING
        }
        fingers[finger.id] = finger
        most = maxOf(most, fingers.size)
        when (doing) {
            Doing.DRAGGING -> return // un segundo dedo no debe soltar lo que se arrastra
            Doing.NOTHING -> if (fingers.size == 1) return else doing = Doing.TOUCHING
            Doing.HOLDING, Doing.POINTING, Doing.PANNING -> doing = Doing.TOUCHING
            Doing.TOUCHING, Doing.TURNING, Doing.ZOOMING -> Unit
        }
        measure()
        cancelHold()
        if (fingers.size == 1) cancelHold = later.run(HOLD_TIME, ::hold)
    }

    /** @param moved Todos los que tocan, se hayan movido o no. */
    fun move(moved: List<Finger>) {
        for (finger in moved) if (finger.id in fingers) fingers[finger.id] = finger
        val now = middle()
        // Si ya se levantó alguno, los que quedan están terminando un toque.
        if ((doing == Doing.TOUCHING || doing == Doing.HOLDING) && fingers.size == most) decide(now)
        when (doing) {
            Doing.DRAGGING -> drag()
            Doing.POINTING -> viewport.locate(now.x, now.y).let { input.move(it.x, it.y, modifiers.held) }
            Doing.PANNING -> pan(now)
            Doing.TURNING -> turn(now)
            Doing.ZOOMING -> zoom(now)
            Doing.NOTHING, Doing.TOUCHING, Doing.HOLDING -> return
        }
        last = now
        lastSpan = span()
    }

    fun up(id: Int, time: Long) {
        val finger = fingers[id] ?: return
        if (doing == Doing.DRAGGING && finger === fingers.values.first()) {
            press(PointerButton.LEFT, false, finger.x, finger.y)
            modifiers.use()
            doing = Doing.NOTHING
        }
        fingers.remove(id)
        cancelHold()
        if (fingers.isNotEmpty()) {
            // Lo que quede de un gesto de varios dedos no es otro gesto.
            if (doing != Doing.TOUCHING && doing != Doing.DRAGGING) doing = Doing.NOTHING
            return
        }
        when (doing) {
            Doing.HOLDING -> click(PointerButton.RIGHT, start)
            Doing.TOUCHING -> if (most == 1) tap(time) else if (time - startTime <= TAP_TIME) tapWithMany()
            else -> Unit
        }
        doing = Doing.NOTHING
    }

    /** El sistema se quedó con el gesto, o se cerró la vista. */
    fun cancel() {
        cancelHold()
        if (doing == Doing.DRAGGING) fingers.values.first().let { press(PointerButton.LEFT, false, it.x, it.y) }
        fingers.clear()
        doing = Doing.NOTHING
    }

    private fun hold() {
        if (doing != Doing.TOUCHING || fingers.size != 1) return
        doing = Doing.HOLDING
        feel()
    }

    /** Pasada cierta distancia, los dedos ya dicen qué quieren hacer. */
    private fun decide(now: Point) {
        val moved = hypot(now.x - start.x, now.y - start.y)
        val opened = abs(span() - startSpan)
        val limit = SLOP * pixels
        if (moved <= limit && opened <= limit) return
        cancelHold()
        val before = doing
        doing = when (fingers.size) {
            1 -> when {
                before == Doing.HOLDING -> Doing.DRAGGING
                viewport.isZoomed -> Doing.PANNING
                else -> Doing.POINTING
            }
            2 -> if (opened > moved) Doing.ZOOMING else Doing.TURNING
            else -> Doing.NOTHING
        }
        if (doing == Doing.DRAGGING) press(PointerButton.LEFT, true, start.x, start.y)
    }

    private fun drag() {
        val finger = fingers.values.first()
        viewport.locate(finger.x, finger.y).let { input.move(it.x, it.y, modifiers.held) }
    }

    private fun pan(now: Point) {
        viewport.pan(now.x - last.x, now.y - last.y)
        viewChanged()
    }

    private fun zoom(now: Point) {
        viewport.pan(now.x - last.x, now.y - last.y)
        if (lastSpan > 0) viewport.zoomBy(span() / lastSpan, now.x, now.y)
        viewChanged()
    }

    /** Lo que se ve sigue a los dedos, como en cualquier app del móvil. */
    private fun turn(now: Point) {
        val place = viewport.locate(start.x, start.y)
        val step = WHEEL_STEP * pixels
        input.turn(-(now.x - last.x) / step, (now.y - last.y) / step, place.x, place.y, modifiers.held)
    }

    private fun tap(time: Long) {
        // El segundo toque nunca cae justo en el mismo sitio, y el PC solo ve un doble clic si es así.
        val isSecond = time - tapTime <= DOUBLE_TIME && hypot(start.x - tapPlace.x, start.y - tapPlace.y) <= DOUBLE_SLOP * pixels
        val place = if (isSecond) tapPlace else start
        click(PointerButton.LEFT, place)
        tapTime = time
        tapPlace = place
    }

    private fun tapWithMany() = when (most) {
        2 -> click(PointerButton.RIGHT, start)
        3 -> click(PointerButton.MIDDLE, start)
        else -> Unit
    }

    private fun click(button: PointerButton, place: Point) {
        press(button, true, place.x, place.y)
        press(button, false, place.x, place.y)
        modifiers.use()
    }

    private fun press(button: PointerButton, isDown: Boolean, x: Double, y: Double) {
        val place = viewport.locate(x, y)
        input.press(button, isDown, place.x, place.y, modifiers.held)
    }

    private fun measure() {
        start = middle()
        last = start
        startSpan = span()
        lastSpan = startSpan
    }

    private fun middle() = Point(fingers.values.sumOf { it.x } / fingers.size, fingers.values.sumOf { it.y } / fingers.size)

    /** Separación de los dos primeros dedos. */
    private fun span(): Double {
        if (fingers.size < 2) return 0.0
        val (one, two) = fingers.values.toList()
        return hypot(one.x - two.x, one.y - two.y)
    }

    private companion object {
        // En milisegundos.
        const val HOLD_TIME = 400L
        const val TAP_TIME = 350L
        const val DOUBLE_TIME = 400L

        // En dp.
        const val SLOP = 10.0
        const val DOUBLE_SLOP = 40.0
        const val EDGE = 24.0
        const val WHEEL_STEP = 40.0
    }
}
