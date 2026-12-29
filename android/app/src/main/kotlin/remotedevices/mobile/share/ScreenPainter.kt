package remotedevices.mobile.share

import android.graphics.SurfaceTexture
import android.opengl.EGL14
import android.opengl.EGLConfig
import android.opengl.EGLExt
import android.opengl.GLES11Ext
import android.opengl.GLES20
import android.view.Surface
import java.io.Closeable
import java.nio.ByteBuffer
import java.nio.ByteOrder

/**
 * Copia lo último de la pantalla a la entrada del codificador cuando se le pide, y no cada vez que cambia. Así una red lenta
 * salta imágenes en vez de acumularlas. Se usa entero desde un solo hilo.
 *
 * @param target Entrada del codificador.
 * @param source Donde pinta Android la pantalla.
 */
internal class ScreenPainter(target: Surface, private val source: SurfaceTexture) : Closeable {
    private val display = EGL14.eglGetDisplay(EGL14.EGL_DEFAULT_DISPLAY)
    private val context: android.opengl.EGLContext
    private val surface: android.opengl.EGLSurface
    private val program: Int
    private val picture = IntArray(1)
    private val transform = FloatArray(16)
    private var isAttached = false

    init {
        check(EGL14.eglInitialize(display, IntArray(1), 0, IntArray(1), 0))
        val config = chooseConfig()
        context = EGL14.eglCreateContext(
            display, config, EGL14.EGL_NO_CONTEXT, intArrayOf(EGL14.EGL_CONTEXT_CLIENT_VERSION, 2, EGL14.EGL_NONE), 0,
        )
        surface = EGL14.eglCreateWindowSurface(display, config, target, intArrayOf(EGL14.EGL_NONE), 0)
        try {
            check(EGL14.eglMakeCurrent(display, surface, surface, context)) { "EGL ${EGL14.eglGetError()}" }
            program = link()
            GLES20.glGenTextures(1, picture, 0)
            source.attachToGLContext(picture[0])
            isAttached = true
            prepare()
        } catch (error: RuntimeException) {
            close()
            throw error
        }
    }

    /** Toma lo más nuevo. Si se juntaron varias imágenes, salta a la última. */
    fun update() {
        var seen: Long
        do {
            seen = source.timestamp
            source.updateTexImage()
        } while (source.timestamp != seen)
        source.getTransformMatrix(transform)
    }

    /** @param time Hora de la imagen en nanosegundos. */
    fun paint(time: Long) {
        GLES20.glUniformMatrix4fv(GLES20.glGetUniformLocation(program, "transform"), 1, false, transform, 0)
        GLES20.glDrawArrays(GLES20.GL_TRIANGLE_STRIP, 0, 4)
        EGLExt.eglPresentationTimeANDROID(display, surface, time)
        check(EGL14.eglSwapBuffers(display, surface)) { "EGL ${EGL14.eglGetError()}" }
    }

    override fun close() {
        if (isAttached) source.detachFromGLContext()
        isAttached = false
        EGL14.eglMakeCurrent(display, EGL14.EGL_NO_SURFACE, EGL14.EGL_NO_SURFACE, EGL14.EGL_NO_CONTEXT)
        EGL14.eglDestroySurface(display, surface)
        EGL14.eglDestroyContext(display, context)
        EGL14.eglReleaseThread()
    }

    private fun chooseConfig(): EGLConfig {
        val wanted = intArrayOf(
            EGL14.EGL_RED_SIZE, 8, EGL14.EGL_GREEN_SIZE, 8, EGL14.EGL_BLUE_SIZE, 8,
            EGL14.EGL_RENDERABLE_TYPE, EGL14.EGL_OPENGL_ES2_BIT, EGLExt.EGL_RECORDABLE_ANDROID, 1, EGL14.EGL_NONE,
        )
        val found = arrayOfNulls<EGLConfig>(1)
        EGL14.eglChooseConfig(display, wanted, 0, found, 0, 1, IntArray(1), 0)
        return checkNotNull(found[0]) { "Este móvil no puede pintar en un codificador." }
    }

    private fun link(): Int {
        val linked = GLES20.glCreateProgram()
        GLES20.glAttachShader(linked, compile(GLES20.GL_VERTEX_SHADER, CORNERS))
        GLES20.glAttachShader(linked, compile(GLES20.GL_FRAGMENT_SHADER, COLORS))
        GLES20.glLinkProgram(linked)
        val status = IntArray(1)
        GLES20.glGetProgramiv(linked, GLES20.GL_LINK_STATUS, status, 0)
        check(status[0] == GLES20.GL_TRUE) { GLES20.glGetProgramInfoLog(linked) }
        return linked
    }

    private fun compile(type: Int, code: String): Int {
        val shader = GLES20.glCreateShader(type)
        GLES20.glShaderSource(shader, code)
        GLES20.glCompileShader(shader)
        val status = IntArray(1)
        GLES20.glGetShaderiv(shader, GLES20.GL_COMPILE_STATUS, status, 0)
        check(status[0] == GLES20.GL_TRUE) { GLES20.glGetShaderInfoLog(shader) }
        return shader
    }

    /** Un rectángulo que ocupa toda la imagen. No cambia, así que se deja puesto una vez. */
    private fun prepare() {
        GLES20.glUseProgram(program)
        for (filter in intArrayOf(GLES20.GL_TEXTURE_MIN_FILTER, GLES20.GL_TEXTURE_MAG_FILTER)) {
            GLES20.glTexParameteri(GLES11Ext.GL_TEXTURE_EXTERNAL_OES, filter, GLES20.GL_LINEAR)
        }
        val place = GLES20.glGetAttribLocation(program, "place")
        val square = floatArrayOf(0f, 0f, 1f, 0f, 0f, 1f, 1f, 1f)
        val corners = ByteBuffer.allocateDirect(square.size * Float.SIZE_BYTES).order(ByteOrder.nativeOrder()).asFloatBuffer()
        corners.put(square).position(0)
        GLES20.glEnableVertexAttribArray(place)
        GLES20.glVertexAttribPointer(place, 2, GLES20.GL_FLOAT, false, 0, corners)
    }

    private companion object {
        const val CORNERS = """
            attribute vec2 place;
            uniform mat4 transform;
            varying vec2 point;
            void main() {
                point = (transform * vec4(place, 0.0, 1.0)).xy;
                gl_Position = vec4(place * 2.0 - 1.0, 0.0, 1.0);
            }
        """

        const val COLORS = """
            #extension GL_OES_EGL_image_external : require
            precision mediump float;
            uniform samplerExternalOES picture;
            varying vec2 point;
            void main() {
                gl_FragColor = texture2D(picture, point);
            }
        """
    }
}
