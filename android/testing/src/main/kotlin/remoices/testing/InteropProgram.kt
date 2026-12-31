package remoices.testing

import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assumptions.assumeTrue
import java.io.Closeable
import java.io.File
import java.nio.file.Files
import java.util.concurrent.TimeUnit

/** Carpeta de las pruebas en C#, para usar lo que comparten los dos lenguajes. */
val sharedTests = File(System.getProperty("remoices.tests"))

/**
 * El agente de verdad, en C#, en otro proceso y sin ventana. Obedece una orden por línea.
 *
 * @param isViewer Es el visor en vez del agente: no espera conexiones, las abre.
 * @param display Pantalla X que ve y maneja. Sin ella usa una pantalla y un teclado inventados.
 */
class InteropProgram(private val display: String? = null, private val isViewer: Boolean = false) : Closeable {
    private val folder = Files.createTempDirectory("remoices-interop").toFile()
    private var process: Process

    var port = 0
        private set

    lateinit var id: String
        private set

    init {
        assumeTrue(program.exists() || System.getenv("REMOICES_REQUIRE_INTEROP") != null, "Falta compilar tests/Remoices.Interop.")
        process = start()
    }

    /** Manda una orden y espera su respuesta. */
    fun ask(order: String): String = synchronized(this) {
        process.outputStream.write((order + "\n").toByteArray())
        process.outputStream.flush()
        answer()
    }

    /** Muestra un código nuevo. */
    fun newCode(): String = ask("code")

    /** Cierra el programa y lo abre otra vez, con la misma clave y en el mismo puerto. */
    fun restart() {
        stop()
        process = start()
    }

    override fun close() {
        stop()
        folder.deleteRecursively()
    }

    private fun start(): Process {
        val mode = if (isViewer) "--viewer" else if (display != null) "--desktop" else null
        val command = listOfNotNull("dotnet", program.path, folder.path, port.toString(), mode)
        val started = ProcessBuilder(command).redirectError(ProcessBuilder.Redirect.INHERIT).apply {
            environment()["XDG_SESSION_TYPE"] = "x11"
            environment().remove("WAYLAND_DISPLAY")
            display?.let { environment()["DISPLAY"] = it }
        }.start()
        process = started
        reader = started.inputStream.bufferedReader()
        val (openPort, openId) = answer().split(' ')
        port = openPort.toInt()
        id = openId
        return started
    }

    private lateinit var reader: java.io.BufferedReader

    private fun answer(): String = reader.readLine() ?: error("El agente se cerró.")

    private fun stop() {
        process.outputStream.close()
        process.waitFor()
    }

    private companion object {
        val program = File(sharedTests, "Remoices.Interop/bin/Release/net10.0/Remoices.Interop.dll")
    }
}

/** Espera, como mucho estos segundos, a que algo que hace otro hilo o programa llegue a valer lo que se espera. */
fun <T> eventually(expected: T, seconds: Long = 5, actual: () -> T) {
    val limit = System.nanoTime() + TimeUnit.SECONDS.toNanos(seconds)
    while (System.nanoTime() < limit) {
        if (actual() == expected) return
        Thread.sleep(20)
    }
    assertEquals(expected, actual())
}
