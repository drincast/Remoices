package remotedevices.mobile.share

import android.media.MediaCodec
import android.media.MediaCodecInfo
import android.media.MediaFormat
import android.os.Bundle
import android.util.Size
import android.view.Surface
import remotedevices.link.messages.Slice
import remotedevices.phone.screen.EncodedPicture
import java.io.Closeable
import java.io.IOException
import kotlin.math.pow

/**
 * El codificador H.264 del móvil. Manda una sola imagen que se entiende sola, la primera: la conexión no pierde nada, y otra
 * solo gastaría red.
 *
 * @throws IOException Este móvil no tiene uno libre.
 */
internal class VideoEncoder(screen: Size, halfSize: Boolean) : Closeable {
    private val codec = MediaCodec.createEncoderByType(TYPE)
    private val info = MediaCodec.BufferInfo()
    private val bestRate: Int
    private var rate: Int
    private var lastTime = 0L

    /** Lo que hace falta para empezar a entender el video. Va delante de cada imagen que se entiende sola. */
    private var start = ByteArray(0)

    val width: Int
    val height: Int

    /** Donde se pinta lo que se quiere comprimir. */
    val input: Surface

    init {
        val able = codec.codecInfo.getCapabilitiesForType(TYPE).videoCapabilities
        fun fit(divide: Int) = Size(
            screen.width / divide / able.widthAlignment * able.widthAlignment,
            screen.height / divide / able.heightAlignment * able.heightAlignment,
        )

        val size = fit(1).takeIf { !halfSize && able.isSizeSupported(it.width, it.height) } ?: fit(2)
        width = size.width
        height = size.height
        bestRate = able.bitrateRange.clamp((width * height * BITS_PER_PIXEL).coerceIn(LEAST_RATE, MOST_RATE))
        rate = bestRate
        try {
            codec.configure(format(), null, null, MediaCodec.CONFIGURE_FLAG_ENCODE)
            input = codec.createInputSurface()
            codec.start()
        } catch (error: RuntimeException) {
            codec.release()
            throw error
        }
    }

    /** @param qp De 24 a 39. Android no deja elegirlo: cada seis puntos más son la mitad de datos. */
    fun setQuality(qp: Int) {
        val wanted = (bestRate * 2.0.pow((BEST_QP - qp) / 6.0)).toInt()
        if (wanted == rate) return
        rate = wanted
        codec.setParameters(Bundle().apply { putInt(MediaCodec.PARAMETER_KEY_VIDEO_BITRATE, wanted) })
    }

    /** @param limit Cuánto esperar, en milisegundos. */
    fun read(limit: Long): EncodedPicture? {
        val until = System.nanoTime() + limit * 1_000_000
        while (true) {
            val index = codec.dequeueOutputBuffer(info, ((until - System.nanoTime()) / 1_000).coerceAtLeast(0))
            if (index == MediaCodec.INFO_TRY_AGAIN_LATER) return null
            if (index < 0) continue
            val isStart = info.flags and MediaCodec.BUFFER_FLAG_CODEC_CONFIG != 0
            val isKeyFrame = info.flags and MediaCodec.BUFFER_FLAG_KEY_FRAME != 0
            val before = if (isKeyFrame && !isStart) start else NOTHING
            val data = before.copyOf(before.size + info.size)
            val output = checkNotNull(codec.getOutputBuffer(index))
            output.position(info.offset)
            output.get(data, before.size, info.size)
            codec.releaseOutputBuffer(index, false)
            if (isStart) {
                start = data
            } else if (info.size > 0) {
                // La hora también es el nombre de la imagen, así que no se puede repetir.
                lastTime = maxOf(lastTime + 1, info.presentationTimeUs * TICKS_PER_MICROSECOND)
                return EncodedPicture(isKeyFrame, lastTime, Slice(data, 0, data.size))
            }
        }
    }

    override fun close() {
        input.release()
        codec.release()
    }

    private fun format() = MediaFormat.createVideoFormat(TYPE, width, height).apply {
        setInteger(MediaFormat.KEY_COLOR_FORMAT, MediaCodecInfo.CodecCapabilities.COLOR_FormatSurface)
        setInteger(MediaFormat.KEY_BIT_RATE, bestRate)
        setInteger(MediaFormat.KEY_FRAME_RATE, 60)
        setInteger(MediaFormat.KEY_I_FRAME_INTERVAL, 600)
        setInteger(MediaFormat.KEY_PRIORITY, 0)
        setInteger(MediaFormat.KEY_LATENCY, 1)
    }

    private companion object {
        const val TYPE = MediaFormat.MIMETYPE_VIDEO_AVC
        const val BEST_QP = 24
        const val BITS_PER_PIXEL = 4
        const val LEAST_RATE = 2_000_000
        const val MOST_RATE = 12_000_000
        const val TICKS_PER_MICROSECOND = 10L
        val NOTHING = ByteArray(0)
    }
}
