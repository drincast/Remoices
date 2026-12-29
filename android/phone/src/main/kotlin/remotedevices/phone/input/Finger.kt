package remotedevices.phone.input

import remotedevices.link.messages.PointerPlace

/**
 * Convierte el ratón de un visor en un dedo. Android solo acepta gestos enteros, así que un arrastre se manda por trozos:
 * mientras uno se dibuja se junta lo que sigue, y al terminar sale todo como el trozo siguiente. Así el dedo nunca se queda
 * atrás.
 *
 * @param screen Se llama con el cerrojo de esta clase tomado.
 * @param clock Hora en milisegundos de un reloj que nunca retrocede.
 * @param onRefused El sistema no aceptó un trozo.
 */
internal class Finger(private val screen: TouchScreen, private val clock: () -> Long, private val onRefused: () -> Unit) {
    private enum class Kind { DOWN, MOVE, UP }

    private data class Step(val kind: Kind, val spot: Spot, val at: Long)

    private val waiting = ArrayDeque<Step>()

    /** Lo que el visor tiene pulsado ahora. Falso también cuando lo que siga ya no cuenta. */
    private var isHeld = false

    private var isDrawing = false

    /** Dónde quedó el dedo, o nada si no está tocando. */
    private var touching: Spot? = null
    private var touchedAt = 0L
    private var liftedAt = Long.MIN_VALUE / 2

    private var wheel: Wheel? = null

    private class Wheel(val spot: Spot, val right: Int, val down: Int)

    @Synchronized
    fun down(spot: Spot) {
        // Más que esto no lo hace una mano: el sistema está parado o el visor está mal hecho.
        if (isHeld || waiting.size >= MOST_WAITING) return
        isHeld = true
        wheel = null
        add(Kind.DOWN, spot)
    }

    @Synchronized
    fun move(spot: Spot) {
        if (!isHeld) return
        if (waiting.size >= MOST_WAITING && waiting.last().kind == Kind.MOVE) waiting.removeLast()
        add(Kind.MOVE, spot)
    }

    @Synchronized
    fun up(spot: Spot) {
        if (!isHeld) return
        isHeld = false
        add(Kind.UP, spot)
    }

    /** Levanta el dedo donde esté. */
    @Synchronized
    fun lift() {
        wheel = null
        if (isHeld) up(waiting.lastOrNull()?.spot ?: touching!!)
    }

    /**
     * Desliza la pantalla como lo haría la rueda.
     *
     * @param right Cuánto avanzar hacia la derecha, en partes de la pantalla como las de [Spot].
     * @param down Lo mismo hacia abajo.
     */
    @Synchronized
    fun turn(spot: Spot, right: Int, down: Int) {
        if (isHeld) return
        val before = wheel
        wheel = Wheel(
            spot,
            ((before?.right ?: 0) + right).coerceIn(-MOST_TURN, MOST_TURN),
            ((before?.down ?: 0) + down).coerceIn(-MOST_TURN, MOST_TURN),
        )
        next()
    }

    private fun add(kind: Kind, spot: Spot) {
        waiting.addLast(Step(kind, spot, clock()))
        next()
    }

    private fun next() {
        if (isDrawing) return
        if (waiting.isEmpty()) swipe()
        val first = waiting.firstOrNull() ?: return
        val from = touching
        val steps = take()
        val last = steps.last()
        val isLast = last.kind == Kind.UP
        val spots = (listOfNotNull(from) + steps.map(Step::spot)).withoutRepeats()
        // Quieto y ya tocando, el tiempo que pasó cuenta: alargarlo convertiría un toque en una pulsación larga.
        val start = if (from == null) first.at else if (spots.size == 1) clock() else touchedAt
        val stroke = Stroke(
            spots,
            delay = if (from == null) (liftedAt + BETWEEN_TOUCHES - clock()).coerceAtLeast(0) else 0,
            duration = (last.at - start).coerceIn(SHORTEST, LONGEST),
            isFirst = from == null,
            isLast,
        )
        touching = if (isLast) null else last.spot
        touchedAt = last.at
        if (isLast) liftedAt = clock() + stroke.delay + stroke.duration
        isDrawing = screen.draw(stroke, ::finished)
        if (!isDrawing) {
            // Lo que quede no debe salir más tarde, cuando ya nadie lo espera.
            waiting.clear()
            touching = null
            isHeld = false
            wheel = null
            onRefused()
        }
    }

    /** Lo que cabe en un trozo: hasta que se levante el dedo o se quede quieto un rato, que no es lo mismo que ir despacio. */
    private fun take(): List<Step> {
        val steps = mutableListOf<Step>()
        var spot = touching
        var at = touchedAt
        while (waiting.isNotEmpty()) {
            val step = waiting.first()
            if (steps.isNotEmpty() && step.spot == spot && step.at - at >= PAUSE) break
            steps += waiting.removeFirst()
            if (step.kind == Kind.UP) break
            spot = step.spot
            at = step.at
        }
        return steps
    }

    @Synchronized
    private fun finished(isComplete: Boolean) {
        isDrawing = false
        if (!isComplete) forget()
        next()
    }

    /** Si el dedo seguía en la pantalla, ya no está. Lo que quedaba de ese arrastre no debe convertirse en otro toque. */
    private fun forget() {
        val wasLifted = touching == null
        touching = null
        if (wasLifted) return
        while (waiting.isNotEmpty() && waiting.first().kind != Kind.DOWN) waiting.removeFirst()
        if (waiting.isEmpty()) isHeld = false
    }

    /** Un deslizamiento que se detiene antes de soltar, para que la pantalla no siga corriendo sola. */
    private fun swipe() {
        val turn = wheel ?: return
        val right = turn.right.coerceIn(-MOST_SWIPE, MOST_SWIPE)
        val down = turn.down.coerceIn(-MOST_SWIPE, MOST_SWIPE)
        wheel = Wheel(turn.spot, turn.right - right, turn.down - down).takeIf { it.right != 0 || it.down != 0 }
        if (right == 0 && down == 0) return

        // Para ver lo que hay más abajo, el dedo sube.
        val from = Spot(startOf(turn.spot.x, -right), startOf(turn.spot.y, -down))
        val to = Spot(from.x - right, from.y - down)
        val now = clock()
        waiting += Step(Kind.DOWN, from, now)
        waiting += Step(Kind.MOVE, to, now + SWIPE)
        waiting += Step(Kind.UP, to, now + SWIPE + PAUSE)
    }

    /** El punto más cercano desde el que el recorrido entero queda lejos de los bordes, donde Android tiene sus gestos. */
    private fun startOf(wanted: Int, distance: Int): Int =
        wanted.coerceIn(EDGE - minOf(distance, 0), PointerPlace.MAXIMUM - EDGE - maxOf(distance, 0))

    private fun List<Spot>.withoutRepeats() = filterIndexed { index, spot -> index == 0 || spot != this[index - 1] }

    private companion object {
        const val MOST_WAITING = 200

        const val SHORTEST = 10L
        const val LONGEST = 100L

        /** Quieto desde aquí, Android entiende que el dedo se detuvo y no lanza la pantalla al soltar. */
        const val PAUSE = 60L

        /** Dos toques más seguidos que esto Android no los cuenta como doble toque. */
        const val BETWEEN_TOUCHES = 50L

        const val SWIPE = 90L
        const val EDGE = PointerPlace.MAXIMUM / 10
        const val MOST_SWIPE = PointerPlace.MAXIMUM * 6 / 10
        const val MOST_TURN = PointerPlace.MAXIMUM * 2
    }
}
