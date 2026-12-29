package remoices.phone

import remoices.link.LinkException
import remoices.link.LinkProblem
import remoices.link.identity.MachineIdentity
import remoices.link.identity.PeerId
import remoices.link.identity.PeerStore
import remoices.link.identity.TrustedPeer
import remoices.link.messages.DeviceKind
import remoices.link.messages.Hello
import remoices.link.messages.HelloIntent
import remoices.link.messages.MessageType
import remoices.link.messages.PayloadReader
import remoices.link.messages.Refused
import remoices.link.messages.Welcome
import remoices.link.pairing.PairingWindow
import remoices.link.transport.DEFAULT_PORT
import remoices.link.transport.Deadline
import remoices.link.transport.LinkSession
import remoices.link.transport.MessagePipe
import remoices.link.transport.SecureChannel
import java.io.Closeable
import java.io.IOException
import java.net.InetAddress
import java.net.InetSocketAddress
import java.net.ServerSocket
import java.net.Socket
import java.util.concurrent.CountDownLatch
import java.util.concurrent.TimeUnit
import kotlin.concurrent.thread

/**
 * Lo que necesita [PhoneHost].
 *
 * @property name Nombre con el que se presenta este móvil.
 * @property features Lo que se ofrece a quien se conecta, en el orden en que empieza.
 * @property admits Si se atiende lo que llega a esa dirección de este móvil. Deja fuera la red de datos.
 */
class PhoneHostOptions(
    val name: String,
    val identity: MachineIdentity,
    val peers: PeerStore,
    val pairing: PairingWindow,
    val notice: ConnectionNotice,
    val features: List<(LinkSession) -> PhoneFeature>,
    val port: Int = DEFAULT_PORT,
    val admits: (InetAddress) -> Boolean = { true },
)

/**
 * Espera conexiones mientras se comparte la pantalla y decide quién entra: solo equipos emparejados, de uno en uno y con el
 * aviso a la vista. Sigue las mismas reglas que el agente de un PC.
 *
 * @throws IOException El puerto está ocupado.
 */
class PhoneHost(private val options: PhoneHostOptions) : Closeable {
    private val gate = Any()
    private val greeting = mutableListOf<InetAddress>()
    private var active: Visit? = null
    private var isStopped = false

    private val listener = ServerSocket().apply {
        reuseAddress = true
        try {
            bind(InetSocketAddress(options.port), MAXIMUM_GREETINGS)
        } catch (error: IOException) {
            close()
            throw error
        }
    }

    val port: Int = listener.localPort

    /** Nombre de quien está conectado, o nada. */
    val activePeer: String? get() = synchronized(gate) { active?.peer?.name }

    /** Alguien entró, salió o se emparejó. Avisa en cualquier hilo. */
    @Volatile
    var onChanged: () -> Unit = {}

    fun start() {
        thread(isDaemon = true, name = "Phone accept") { acceptAll() }
    }

    /** Corta la conexión abierta, si hay una. */
    fun cut() = synchronized(gate) { active }?.cut(LinkProblem.CLOSED) ?: Unit

    /** Deja de confiar en un equipo. Si está conectado, lo corta. */
    fun revoke(id: PeerId) {
        val visit = synchronized(gate) {
            // Dentro del mismo cerrojo que la entrada, para que nadie se cuele entre la consulta y el borrado.
            options.peers.forget(id)
            active?.takeIf { it.peer.id == id }
        }
        visit?.cut(LinkProblem.NOT_PAIRED)
    }

    override fun close() {
        val visit = synchronized(gate) {
            isStopped = true
            active
        }
        listener.close()
        visit?.cut(LinkProblem.CLOSED)
        visit?.left?.await(LEAVE_WAIT, TimeUnit.MILLISECONDS)
    }

    private fun acceptAll() {
        while (true) {
            val socket = try {
                listener.accept()
            } catch (_: IOException) {
                if (synchronized(gate) { isStopped }) return
                Thread.sleep(200)
                continue
            }
            val address = socket.inetAddress
            if (options.admits(socket.localAddress) && enterGreeting(address)) {
                thread(isDaemon = true, name = "Phone visit") { serve(socket, address) }
            } else {
                quietly { socket.close() }
            }
        }
    }

    private fun serve(socket: Socket, address: InetAddress) {
        var isGreeting = true
        fun leaveGreeting() {
            if (isGreeting) synchronized(gate) { greeting.remove(address) }
            isGreeting = false
        }

        var visit: Visit? = null
        try {
            val pipe: MessagePipe
            Deadline.closing(socket, GREETING_TIMEOUT).use {
                pipe = MessagePipe(SecureChannel.accept(socket, options.identity))
                visit = greet(pipe)
            }
            leaveGreeting()
            visit?.let(::attend)
        } catch (_: LinkException) {
            // El otro ya sabe el motivo, o no habla este protocolo. Un curioso no merece ni un aviso.
        } catch (_: IOException) {
            // Lo mismo: se cortó o no se pudo guardar la confianza, y entonces el otro tampoco la guarda.
        } catch (_: RuntimeException) {
            // Lo que llega de fuera no puede tumbar la app, venga como venga.
        } finally {
            quietly { socket.close() }
            leaveGreeting()
            visit?.let(::leave)
            onChanged()
        }
    }

    /** Decide si entra. Solo devuelve algo cuando ya tiene su sitio reservado. */
    private fun greet(pipe: MessagePipe): Visit? {
        try {
            val hello = Hello.read(pipe.expect(MessageType.HELLO))
            if (hello.intent == HelloIntent.PAIR) {
                options.pairing.accept(pipe, options.identity.id, options.name) {
                    options.peers.trust(TrustedPeer(it, hello.name, "", System.currentTimeMillis()))
                }
                return null
            }
            return enter(pipe)
        } catch (error: LinkException) {
            if (error.problem != LinkProblem.CLOSED) pipe.write(MessageType.REFUSED, Refused(error.problem).write())
            throw error
        }
    }

    private fun enter(pipe: MessagePipe): Visit {
        var isBack = false
        while (true) {
            val same = synchronized(gate) {
                if (isStopped) throw refusal(LinkProblem.CLOSED)
                val peer = options.peers.find(pipe.peer) ?: throw refusal(LinkProblem.NOT_PAIRED)
                val current = active ?: return Visit(peer, pipe).also { active = it }
                if (current.peer.id != peer.id || isBack) throw refusal(LinkProblem.BUSY)
                current
            }

            // Es el mismo equipo que vuelve después de un corte de red: la conexión vieja ya no le sirve.
            isBack = true
            same.pipe.close()
            same.left.await(LEAVE_WAIT, TimeUnit.MILLISECONDS)
        }
    }

    private fun attend(visit: Visit) {
        if (!options.notice.show(visit.peer.name)) {
            visit.pipe.write(MessageType.REFUSED, Refused(LinkProblem.NO_NOTICE).write())
            throw refusal(LinkProblem.NO_NOTICE)
        }

        // Quien está conectado ve esta pantalla: con el código a la vista podría emparejar otro equipo sin permiso.
        options.pairing.close()
        visit.pipe.write(MessageType.WELCOME, Welcome(options.name).write())
        onChanged()

        val session = LinkSession(visit.pipe)
        val features = mutableListOf<PhoneFeature>()
        try {
            visit.session = session
            session.post(MessageType.DEVICE_KIND, DeviceKind.PHONE.write())
            for (create in options.features) features += create(session)
            val ended = CountDownLatch(1)
            session.onEnded { ended.countDown() }
            session.start { message -> if (features.none { it.handle(message) }) throw PayloadReader.malformed() }
            ended.await()
        } finally {
            session.close()
            features.asReversed().forEach(PhoneFeature::close)
        }
    }

    private fun leave(visit: Visit) {
        // El aviso se quita al final, cuando ya no queda nada en marcha.
        options.notice.hide()
        synchronized(gate) { active = null }
        visit.left.countDown()
    }

    private fun enterGreeting(address: InetAddress): Boolean = synchronized(gate) {
        val hasRoom = greeting.size < MAXIMUM_GREETINGS && greeting.count { it == address } < MAXIMUM_GREETINGS_PER_ADDRESS
        if (hasRoom) greeting += address
        hasRoom
    }

    private fun refusal(problem: LinkProblem) = LinkException(problem, "No se dejó entrar: $problem.")

    private inline fun quietly(action: () -> Unit) {
        try {
            action()
        } catch (_: IOException) {
            // Ya no se va a usar.
        }
    }

    /** Un equipo emparejado que está dentro. */
    private class Visit(val peer: TrustedPeer, val pipe: MessagePipe) {
        val left = CountDownLatch(1)

        @Volatile
        var session: LinkSession? = null

        fun cut(problem: LinkProblem) {
            session?.close(problem)
            pipe.close()
        }
    }

    private companion object {
        const val MAXIMUM_GREETINGS = 16
        const val MAXIMUM_GREETINGS_PER_ADDRESS = 4
        const val GREETING_TIMEOUT = 20_000L
        const val LEAVE_WAIT = 3_000L
    }
}
