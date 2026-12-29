package remotedevices.pc.touch

import kotlin.math.max
import kotlin.math.min

/** Un punto, en píxeles de la vista o en partes de la pantalla del PC según quién lo dé. */
data class Point(val x: Double, val y: Double)

/**
 * Qué parte de la pantalla del PC se ve y a qué tamaño. Con zoom 1 cabe entera. No deja que se escape de la vista: si sobra
 * sitio va centrada, y si no, nunca queda un hueco en un borde.
 */
class Viewport {
    private var viewWidth = 0.0
    private var viewHeight = 0.0
    private var pictureWidth = 0.0
    private var pictureHeight = 0.0

    // El punto de la pantalla del PC que está en el centro de la vista, de 0 a 1.
    private var centerX = 0.5
    private var centerY = 0.5

    var zoom = 1.0
        private set

    /** Píxeles de la vista por cada píxel de la imagen. */
    val scale: Double
        get() = if (isReady) min(viewWidth / pictureWidth, viewHeight / pictureHeight) * zoom else 0.0

    /** Tamaño y sitio de la pantalla del PC entera, en píxeles de la vista. Puede salirse de ella. */
    val width: Double get() = pictureWidth * scale

    val height: Double get() = pictureHeight * scale

    val left: Double get() = viewWidth / 2 - centerX * width

    val top: Double get() = viewHeight / 2 - centerY * height

    val isZoomed: Boolean get() = zoom > 1.0

    private val isReady get() = viewWidth > 0 && viewHeight > 0 && pictureWidth > 0 && pictureHeight > 0

    /** Cambia al girar el móvil o al salir el teclado. Se sigue viendo la misma parte. */
    fun setView(width: Int, height: Int) {
        viewWidth = width.toDouble()
        viewHeight = height.toDouble()
        keepInside()
    }

    /** La misma pantalla a otro tamaño se ve igual; con otra forma, vuelve a verse entera. */
    fun setPicture(width: Int, height: Int) {
        val sameShape = isReady && kotlin.math.abs(width / height.toDouble() - pictureWidth / pictureHeight) < 0.02
        pictureWidth = width.toDouble()
        pictureHeight = height.toDouble()
        if (!sameShape) reset()
        keepInside()
    }

    fun reset() {
        zoom = 1.0
        centerX = 0.5
        centerY = 0.5
    }

    fun pan(x: Double, y: Double) {
        if (!isReady) return
        centerX -= x / width
        centerY -= y / height
        keepInside()
    }

    /** Acerca o aleja sin mover lo que hay en ese punto de la vista. */
    fun zoomBy(factor: Double, x: Double, y: Double) {
        if (!isReady || factor.isNaN() || factor <= 0) return
        val before = locate(x, y)
        zoom = (zoom * factor).coerceIn(1.0, MAXIMUM_ZOOM)
        val after = locate(x, y)
        centerX += before.x - after.x
        centerY += before.y - after.y
        keepInside()
    }

    /** Dónde cae en la pantalla del PC un punto de la vista. Entre 0 y 1 si está dentro. */
    fun locate(x: Double, y: Double): Point =
        if (isReady) Point((x - left) / width, (y - top) / height) else Point(0.0, 0.0)

    /** Si se tocó la imagen. Un poco fuera también vale: los bordes son difíciles de acertar con el dedo. */
    fun contains(x: Double, y: Double, margin: Double): Boolean =
        isReady && x >= left - margin && x <= left + width + margin &&
            y >= top - margin && y <= top + height + margin

    private fun keepInside() {
        if (!isReady) return
        centerX = keepInside(centerX, viewWidth / width)
        centerY = keepInside(centerY, viewHeight / height)
    }

    /** @param visible Parte de la pantalla que cabe a lo ancho o a lo alto. */
    private fun keepInside(center: Double, visible: Double): Double =
        if (visible >= 1) 0.5 else max(visible / 2, min(1 - visible / 2, center))

    companion object {
        const val MAXIMUM_ZOOM = 8.0
    }
}
