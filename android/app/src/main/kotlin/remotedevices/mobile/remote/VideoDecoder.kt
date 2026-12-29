package remotedevices.mobile.remote

import android.media.MediaCodec
import android.media.MediaCodecInfo
import android.media.MediaFormat
import android.os.Build
import android.os.Handler
import android.os.HandlerThread
import android.view.Surface
import remotedevices.link.messages.ScreenFrame
import java.io.Closeable
import java.util.concurrent.LinkedBlockingQueue
import java.util.concurrent.TimeUnit

/** El decodificador H.264 del móvil, para imágenes de un tamaño. Pinta cada una en cuanto la tiene. */
internal class VideoDecoder(surface: Surface, private val width: Int, private val height: Int) : Closeable {
    private val thread = HandlerThread("Decoder").apply { start() }
    private val codec = MediaCodec.createDecoderByType(MediaFormat.MIMETYPE_VIDEO_AVC)
    private val free = LinkedBlockingQueue<Int>()
    private var count = 0L

    init {
        val format = MediaFormat.createVideoFormat(MediaFormat.MIMETYPE_VIDEO_AVC, width, height)
        // Lo que ocupa sin comprimir: ninguna imagen comprimida es más grande.
        format.setInteger(MediaFormat.KEY_MAX_INPUT_SIZE, width * height * 3 / 2)
        format.setInteger(MediaFormat.KEY_PRIORITY, 0)
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.R && hasLowLatency()) format.setInteger(MediaFormat.KEY_LOW_LATENCY, 1)
        codec.setCallback(Answers(), Handler(thread.looper))
        codec.configure(format, surface, null, 0)
        codec.start()
    }

    fun fits(frame: ScreenFrame) = frame.width == width && frame.height == height

    /** @throws IllegalStateException El decodificador falló. */
    fun decode(frame: ScreenFrame) {
        val index = free.poll(STUCK_AFTER, TimeUnit.SECONDS) ?: BROKEN
        check(index != BROKEN) { "El decodificador dejó de responder." }
        val target = checkNotNull(codec.getInputBuffer(index))
        val data = frame.data
        check(data.length <= target.capacity()) { "La imagen no cabe en el decodificador." }
        target.clear()
        target.put(data.array, data.offset, data.length)
        // La hora solo sirve para el orden: cada imagen se pinta al salir.
        codec.queueInputBuffer(index, 0, data.length, count++ * FRAME_TIME, 0)
    }

    override fun close() {
        codec.release()
        thread.quitSafely()
    }

    private fun hasLowLatency() = Build.VERSION.SDK_INT >= Build.VERSION_CODES.R &&
        codec.codecInfo.getCapabilitiesForType(MediaFormat.MIMETYPE_VIDEO_AVC)
            .isFeatureSupported(MediaCodecInfo.CodecCapabilities.FEATURE_LowLatency)

    private inner class Answers : MediaCodec.Callback() {
        override fun onInputBufferAvailable(codec: MediaCodec, index: Int) {
            free += index
        }

        override fun onOutputBufferAvailable(codec: MediaCodec, index: Int, info: MediaCodec.BufferInfo) = try {
            codec.releaseOutputBuffer(index, info.size > 0)
        } catch (_: IllegalStateException) {
            // Se cerró mientras llegaba.
        }

        override fun onOutputFormatChanged(codec: MediaCodec, format: MediaFormat) = Unit

        override fun onError(codec: MediaCodec, error: MediaCodec.CodecException) {
            free.clear()
            free += BROKEN
        }
    }

    private companion object {
        const val BROKEN = -1
        const val STUCK_AFTER = 5L

        // En microsegundos.
        const val FRAME_TIME = 1000L
    }
}
