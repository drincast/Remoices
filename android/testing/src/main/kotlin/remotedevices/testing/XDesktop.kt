package remotedevices.testing

import org.junit.jupiter.api.Assumptions.abort
import java.io.BufferedReader
import java.io.Closeable
import java.io.File
import java.io.IOException

/** Un escritorio X de verdad, sin monitor. La prueba se omite si falta algún programa. */
class XDesktop : Closeable {
    private val started = mutableListOf<Process>()

    val name: String

    init {
        name = ":" + start("Xvfb", "-displayfd", "1", "-screen", "0", "${WIDTH}x${HEIGHT}x24", "-nolisten", "tcp", "-noreset").readLine()
    }

    /** Abre un programa en el escritorio, y devuelve lo que escriba. */
    fun start(vararg command: String): BufferedReader = try {
        val process = ProcessBuilder(*command).redirectError(File("/dev/null")).apply {
            if (started.isNotEmpty()) environment()["DISPLAY"] = name
            environment()["LC_ALL"] = "C.UTF-8"
            environment()["GTK_IM_MODULE"] = "gtk-im-context-simple"
        }.start()
        started += process
        process.inputStream.bufferedReader()
    } catch (_: IOException) {
        abort("Falta ${command[0]}.")
    }

    override fun close() = started.asReversed().forEach {
        it.destroy()
        it.waitFor()
    }

    companion object {
        const val WIDTH = 640
        const val HEIGHT = 480
    }
}
