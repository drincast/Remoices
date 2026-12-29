package remoices.mobile.remote

import android.annotation.SuppressLint
import android.content.Context
import android.graphics.Matrix
import android.graphics.SurfaceTexture
import android.util.AttributeSet
import android.view.HapticFeedbackConstants
import android.view.KeyEvent
import android.view.MotionEvent
import android.view.Surface
import android.view.TextureView
import android.view.inputmethod.EditorInfo
import android.view.inputmethod.InputConnection
import android.view.inputmethod.InputMethodManager
import android.widget.FrameLayout
import remoices.link.messages.CursorPosition
import remoices.link.messages.CursorShape
import remoices.pc.PcInput
import remoices.pc.keyboard.ModifierKeys
import remoices.pc.keyboard.RemoteText
import remoices.pc.touch.Finger
import remoices.pc.touch.TouchGestures
import remoices.pc.touch.Viewport

/** La pantalla del PC: muestra el video y el puntero, y recoge los dedos y el teclado. */
class PcPictureView(context: Context, attributes: AttributeSet) : FrameLayout(context, attributes) {
    private val viewport = Viewport()
    private val video = TextureView(context)
    private val cursor = CursorView(context, viewport)
    private var gestures: TouchGestures? = null
    private var keys: PcKeys? = null

    /** Teclas puestas en la barra de abajo. */
    val modifiers = ModifierKeys { modifiersChanged() }

    var modifiersChanged: () -> Unit = {}

    /** Ya hay dónde pintar el video. Quien la recibe la suelta. */
    var surfaceReady: (Surface) -> Unit = {}

    init {
        addView(video)
        addView(cursor)
        isFocusable = true
        isFocusableInTouchMode = true
        // Con un teclado de verdad, Android pondría un velo gris encima de la pantalla del PC.
        defaultFocusHighlightEnabled = false
        keepScreenOn = true
        video.surfaceTextureListener = object : TextureView.SurfaceTextureListener {
            override fun onSurfaceTextureAvailable(texture: SurfaceTexture, width: Int, height: Int) = surfaceReady(Surface(texture))

            override fun onSurfaceTextureSizeChanged(texture: SurfaceTexture, width: Int, height: Int) = Unit

            override fun onSurfaceTextureDestroyed(texture: SurfaceTexture) = true

            override fun onSurfaceTextureUpdated(texture: SurfaceTexture) = Unit
        }
    }

    /** Una superficie nueva si ya se puede pintar, o nada si hay que esperar el aviso. */
    fun surface(): Surface? = video.surfaceTexture?.let(::Surface)

    /** Los dedos y el teclado van a este PC. */
    fun control(input: PcInput): RemoteText {
        val text = RemoteText(input, modifiers) { inputMethods.restartInput(this) }
        keys = PcKeys(text)
        gestures = TouchGestures(
            input,
            viewport,
            modifiers,
            resources.displayMetrics.density.toDouble(),
            { wait, action ->
                val later = Runnable(action)
                postDelayed(later, wait)
                return@TouchGestures { removeCallbacks(later) }
            },
            { performHapticFeedback(HapticFeedbackConstants.LONG_PRESS) },
            ::place,
        )
        return text
    }

    /** Se cortó: lo que se toque ya no va a ningún sitio. */
    fun release() {
        gestures?.cancel()
        gestures = null
        keys = null
        cursor.position = null
        modifiers.clear()
        inputMethods.hideSoftInputFromWindow(windowToken, 0)
    }

    fun showKeyboard() {
        requestFocus()
        inputMethods.showSoftInput(this, 0)
    }

    fun setPicture(width: Int, height: Int) {
        viewport.setPicture(width, height)
        place()
    }

    fun moveCursor(position: CursorPosition) {
        cursor.position = position
    }

    fun changeCursor(shape: CursorShape) = cursor.change(shape)

    override fun onSizeChanged(width: Int, height: Int, oldWidth: Int, oldHeight: Int) {
        super.onSizeChanged(width, height, oldWidth, oldHeight)
        viewport.setView(width, height)
        place()
    }

    override fun onInterceptTouchEvent(event: MotionEvent) = true

    // Un toque aquí es un clic allí, y no una acción de este móvil que otro programa pueda pedir.
    @SuppressLint("ClickableViewAccessibility")
    override fun onTouchEvent(event: MotionEvent): Boolean {
        val gestures = gestures ?: return false
        when (event.actionMasked) {
            MotionEvent.ACTION_DOWN, MotionEvent.ACTION_POINTER_DOWN -> gestures.down(finger(event, event.actionIndex), event.eventTime)
            MotionEvent.ACTION_MOVE -> gestures.move(List(event.pointerCount) { finger(event, it) })
            MotionEvent.ACTION_UP, MotionEvent.ACTION_POINTER_UP -> gestures.up(event.getPointerId(event.actionIndex), event.eventTime)
            MotionEvent.ACTION_CANCEL -> gestures.cancel()
        }
        return true
    }

    override fun onCheckIsTextEditor() = keys != null

    override fun onCreateInputConnection(attributes: EditorInfo): InputConnection? {
        val keys = keys ?: return null
        // Lo que se escribe en el PC puede ser una contraseña: el teclado no debe aprenderlo ni proponerlo.
        attributes.inputType = EditorInfo.TYPE_CLASS_TEXT or EditorInfo.TYPE_TEXT_FLAG_NO_SUGGESTIONS or
            EditorInfo.TYPE_TEXT_FLAG_MULTI_LINE
        attributes.imeOptions = EditorInfo.IME_ACTION_NONE or EditorInfo.IME_FLAG_NO_EXTRACT_UI or
            EditorInfo.IME_FLAG_NO_FULLSCREEN or EditorInfo.IME_FLAG_NO_PERSONALIZED_LEARNING
        return PcInputConnection(this, keys)
    }

    override fun onKeyDown(code: Int, event: KeyEvent) = keys?.press(event) == true || super.onKeyDown(code, event)

    override fun onKeyUp(code: Int, event: KeyEvent) = keys?.knows(event) == true || super.onKeyUp(code, event)

    private val inputMethods get() = context.getSystemService(InputMethodManager::class.java)

    private fun finger(event: MotionEvent, index: Int) =
        Finger(event.getPointerId(index), event.getX(index).toDouble(), event.getY(index).toDouble())

    /** El video llena la vista entera; aquí se lleva a su sitio y su tamaño. */
    private fun place() {
        if (width == 0 || height == 0 || viewport.width == 0.0) return
        video.setTransform(
            Matrix().apply {
                setScale((viewport.width / width).toFloat(), (viewport.height / height).toFloat())
                postTranslate(viewport.left.toFloat(), viewport.top.toFloat())
            },
        )
        video.invalidate()
        cursor.invalidate()
    }
}
