package remotedevices.mobile.remote

import android.annotation.SuppressLint
import android.content.Context
import android.graphics.Bitmap
import android.graphics.Canvas
import android.graphics.Matrix
import android.graphics.Paint
import android.view.View
import remotedevices.link.messages.CursorPosition
import remotedevices.link.messages.CursorShape
import remotedevices.pc.touch.Viewport
import java.nio.ByteBuffer

/** El puntero del PC, dibujado encima del video. */
@SuppressLint("ViewConstructor") // solo se crea desde el código
internal class CursorView(context: Context, private val viewport: Viewport) : View(context) {
    private val paint = Paint(Paint.FILTER_BITMAP_FLAG)
    private val place = Matrix()

    // En un móvil, a la escala de la imagen casi no se vería.
    private val smallest = resources.displayMetrics.density / 2
    private var shape: CursorShape? = null
    private var picture: Bitmap? = null

    var position: CursorPosition? = null
        set(value) {
            field = value
            invalidate()
        }

    init {
        importantForAccessibility = IMPORTANT_FOR_ACCESSIBILITY_NO
    }

    fun change(shape: CursorShape) {
        this.shape = shape
        picture = toBitmap(shape)
        invalidate()
    }

    override fun onDraw(canvas: Canvas) {
        val at = position?.takeIf { it.isVisible } ?: return
        val shape = shape ?: return
        val picture = picture ?: return
        val scale = viewport.width / at.screenWidth
        if (scale <= 0) return
        val size = maxOf(scale.toFloat(), smallest)
        place.setTranslate(-shape.hotX.toFloat(), -shape.hotY.toFloat())
        place.postScale(size, size)
        place.postTranslate((viewport.left + at.x * scale).toFloat(), (viewport.top + at.y * scale).toFloat())
        canvas.drawBitmap(picture, place, paint)
    }

    /** Llega en BGRA y Android los guarda en RGBA. La transparencia va igual en los dos. */
    private fun toBitmap(shape: CursorShape): Bitmap {
        val pixels = shape.pixels.toByteArray()
        for (index in pixels.indices step 4) {
            val blue = pixels[index]
            pixels[index] = pixels[index + 2]
            pixels[index + 2] = blue
        }
        return Bitmap.createBitmap(shape.width, shape.height, Bitmap.Config.ARGB_8888)
            .apply { copyPixelsFromBuffer(ByteBuffer.wrap(pixels)) }
    }
}
