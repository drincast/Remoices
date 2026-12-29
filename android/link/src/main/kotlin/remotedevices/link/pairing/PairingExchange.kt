package remotedevices.link.pairing

import org.bouncycastle.crypto.CryptoException
import org.bouncycastle.crypto.agreement.jpake.JPAKEParticipant
import org.bouncycastle.crypto.agreement.jpake.JPAKEPrimeOrderGroups
import org.bouncycastle.crypto.agreement.jpake.JPAKERound1Payload
import org.bouncycastle.crypto.agreement.jpake.JPAKERound2Payload
import org.bouncycastle.crypto.agreement.jpake.JPAKERound3Payload
import org.bouncycastle.crypto.digests.SHA256Digest
import org.bouncycastle.util.BigIntegers
import remotedevices.link.LinkException
import remotedevices.link.LinkProblem
import remotedevices.link.identity.Hex
import remotedevices.link.identity.MachineIdentity
import remotedevices.link.identity.PeerId
import remotedevices.link.messages.Hello
import remotedevices.link.messages.HelloIntent
import remotedevices.link.messages.Message
import remotedevices.link.messages.MessageType
import remotedevices.link.messages.PayloadReader
import remotedevices.link.messages.PayloadWriter
import remotedevices.link.messages.Welcome
import remotedevices.link.transport.MessagePipe
import java.math.BigInteger
import java.security.SecureRandom

/**
 * Comprueba que los dos lados tienen el mismo código sin que el código viaje, con J-PAKE (RFC 8236) de BouncyCastle. Quien
 * escuche o haga de otro equipo no aprende nada que le sirva para probar códigos por su cuenta: solo puede probar uno por
 * intento, y los intentos se cuentan.
 *
 * El acuerdo va atado a esta conexión cifrada y a las huellas de los dos equipos. Si alguien se pone en medio, cada lado ve
 * una conexión distinta y el código correcto tampoco sirve.
 */
internal object PairingExchange {
    /** Grupo de 3072 bits: cada número ocupa 384 bytes. */
    private const val MAXIMUM_NUMBER = 384

    private const val MAXIMUM_TAG = 32

    /** Lado que muestra el código. */
    fun asAgent(pipe: MessagePipe, code: String, me: PeerId) {
        val session = session(pipe, agent = me, viewer = pipe.peer)
        val theirs = "viewer/$session"
        val participant = create("agent/$session", code)

        // La biblioteca pide preparar cada paso propio antes de revisar el del otro; se envía después de revisarlo.
        val round1 = write(participant.createRound1PayloadToSend())
        check { participant.validateRound1PayloadReceived(readRound1(pipe.expect(MessageType.PAIRING_ROUND1), theirs)) }
        pipe.write(MessageType.PAIRING_ROUND1, round1)

        val round2 = write(participant.createRound2PayloadToSend())
        check { participant.validateRound2PayloadReceived(readRound2(pipe.expect(MessageType.PAIRING_ROUND2), theirs)) }
        pipe.write(MessageType.PAIRING_ROUND2, round2)

        // Quien se conecta demuestra primero que tiene el código; si no lo tiene, se va sin la prueba de este lado.
        val key = participant.calculateKeyingMaterial()
        val confirmation = write(participant.createRound3PayloadToSend(key))
        check { participant.validateRound3PayloadReceived(readRound3(pipe.expect(MessageType.PAIRING_CONFIRMATION), theirs), key) }
        pipe.write(MessageType.PAIRING_CONFIRMATION, confirmation)
    }

    /** Lado donde se escribe el código. */
    fun asViewer(pipe: MessagePipe, code: String, me: PeerId) {
        val session = session(pipe, agent = pipe.peer, viewer = me)
        val theirs = "agent/$session"
        val participant = create("viewer/$session", code)

        pipe.write(MessageType.PAIRING_ROUND1, write(participant.createRound1PayloadToSend()))
        check { participant.validateRound1PayloadReceived(readRound1(pipe.expect(MessageType.PAIRING_ROUND1), theirs)) }
        pipe.write(MessageType.PAIRING_ROUND2, write(participant.createRound2PayloadToSend()))
        check { participant.validateRound2PayloadReceived(readRound2(pipe.expect(MessageType.PAIRING_ROUND2), theirs)) }
        val key = participant.calculateKeyingMaterial()
        pipe.write(MessageType.PAIRING_CONFIRMATION, write(participant.createRound3PayloadToSend(key)))
        check { participant.validateRound3PayloadReceived(readRound3(pipe.expect(MessageType.PAIRING_CONFIRMATION), theirs), key) }
    }

    /**
     * Va en el nombre de cada lado dentro del acuerdo. No se lee del otro: se calcula aquí con lo que esta conexión muestra,
     * y si no coincide con lo que calculó él, sus pruebas no valen.
     */
    private fun session(pipe: MessagePipe, agent: PeerId, viewer: PeerId) = "${Hex.encode(pipe.channel.binding)}/$agent/$viewer"

    private fun create(name: String, code: String) =
        JPAKEParticipant(name, code.toCharArray(), JPAKEPrimeOrderGroups.NIST_3072, SHA256Digest(), SecureRandom())

    private fun check(validate: () -> Unit) = try {
        validate()
    } catch (error: CryptoException) {
        throw wrong(error)
    } catch (error: ArithmeticException) {
        throw wrong(error)
    } catch (error: IllegalArgumentException) {
        throw wrong(error)
    } catch (error: IllegalStateException) {
        throw wrong(error)
    }

    private fun wrong(cause: Exception) = LinkException(LinkProblem.WRONG_CODE, "El código no coincide.", cause)

    private fun write(payload: JPAKERound1Payload) =
        writeNumbers(listOf(payload.gx1, payload.gx2, *payload.knowledgeProofForX1, *payload.knowledgeProofForX2))

    private fun readRound1(message: Message, sender: String): JPAKERound1Payload {
        val n = readNumbers(message, 6)
        return JPAKERound1Payload(sender, n[0], n[1], arrayOf(n[2], n[3]), arrayOf(n[4], n[5]))
    }

    private fun write(payload: JPAKERound2Payload) = writeNumbers(listOf(payload.a, *payload.knowledgeProofForX2s))

    private fun readRound2(message: Message, sender: String): JPAKERound2Payload {
        val n = readNumbers(message, 3)
        return JPAKERound2Payload(sender, n[0], arrayOf(n[1], n[2]))
    }

    /** La biblioteca guarda esta marca como un entero con signo, así que puede ser negativa. */
    private fun write(payload: JPAKERound3Payload) = PayloadWriter().bytes(payload.macTag.toByteArray()).written

    private fun readRound3(message: Message, sender: String): JPAKERound3Payload {
        val tag = message.parse { bytes(MAXIMUM_TAG) }
        return if (tag.isEmpty()) throw PayloadReader.malformed() else JPAKERound3Payload(sender, BigInteger(tag))
    }

    private fun writeNumbers(numbers: List<BigInteger>): ByteArray {
        val writer = PayloadWriter()
        for (number in numbers) writer.bytes(BigIntegers.asUnsignedByteArray(number))
        return writer.written
    }

    private fun readNumbers(message: Message, count: Int): List<BigInteger> =
        message.parse { List(count) { BigInteger(1, bytes(MAXIMUM_NUMBER)) } }
}

/** Pide emparejarse con el código que la persona leyó en el otro equipo. */
object PairingRequest {
    /** @return Nombre del otro equipo. Al volver, los dos demostraron tener el mismo código. */
    fun send(pipe: MessagePipe, me: MachineIdentity, myName: String, code: String): String {
        pipe.write(MessageType.HELLO, Hello(HelloIntent.PAIR, myName).write())
        pipe.expect(MessageType.WELCOME)
        PairingExchange.asViewer(pipe, code, me.id)
        return Welcome.read(pipe.expect(MessageType.WELCOME)).name
    }
}
