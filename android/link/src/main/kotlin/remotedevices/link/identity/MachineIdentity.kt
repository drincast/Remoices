package remotedevices.link.identity

import org.bouncycastle.asn1.ASN1EncodableVector
import org.bouncycastle.asn1.ASN1Integer
import org.bouncycastle.asn1.DERBitString
import org.bouncycastle.asn1.DERSequence
import org.bouncycastle.asn1.edec.EdECObjectIdentifiers
import org.bouncycastle.asn1.x500.X500Name
import org.bouncycastle.asn1.x509.AlgorithmIdentifier
import org.bouncycastle.asn1.x509.SubjectPublicKeyInfo
import org.bouncycastle.asn1.x509.Time
import org.bouncycastle.asn1.x509.V3TBSCertificateGenerator
import org.bouncycastle.crypto.params.Ed25519PrivateKeyParameters
import org.bouncycastle.crypto.signers.Ed25519Signer
import java.security.SecureRandom
import java.util.GregorianCalendar
import java.util.TimeZone

/**
 * Clave propia de este equipo, una Ed25519. Se crea una vez y no sale de él: los demás solo ven la parte pública, dentro
 * de un certificado que se firma a sí mismo. Nadie confía en ese certificado por su firma, sino por su huella, que se
 * guarda al emparejar.
 */
class MachineIdentity private constructor(internal val privateKey: Ed25519PrivateKeyParameters) {
    internal val certificate: ByteArray

    val id: PeerId

    init {
        val algorithm = AlgorithmIdentifier(EdECObjectIdentifiers.id_Ed25519)
        val publicKey = SubjectPublicKeyInfo(algorithm, privateKey.generatePublicKey().encoded)
        id = PeerId.fromPublicKey(publicKey.getEncoded("DER"))
        val body = V3TBSCertificateGenerator().apply {
            setSerialNumber(ASN1Integer(1))
            setSignature(algorithm)
            // Sin nombre del equipo dentro: el certificado lo ve cualquiera que se conecte, emparejado o no.
            setIssuer(NAME)
            setSubject(NAME)
            // Las fechas no se comprueban: la confianza se retira olvidando el equipo, no esperando a que caduque.
            setStartDate(newYear(2020))
            setEndDate(newYear(2100))
            setSubjectPublicKeyInfo(publicKey)
        }.generateTBSCertificate()
        val toSign = body.getEncoded("DER")
        val signature = Ed25519Signer().run {
            init(true, privateKey)
            update(toSign, 0, toSign.size)
            generateSignature()
        }
        certificate = DERSequence(
            ASN1EncodableVector().apply {
                add(body)
                add(algorithm)
                add(DERBitString(signature))
            },
        ).getEncoded("DER")
    }

    /** La clave privada, solo para guardarla protegida. Quien la reciba la borra de la memoria al terminar. */
    fun secret(): ByteArray = privateKey.encoded

    override fun toString() = "MachineIdentity($id)"

    companion object {
        const val SECRET_LENGTH = Ed25519PrivateKeyParameters.KEY_SIZE

        private val NAME = X500Name("CN=RemoteDevices")

        fun create() = MachineIdentity(Ed25519PrivateKeyParameters(SecureRandom()))

        fun fromSecret(secret: ByteArray): MachineIdentity {
            require(secret.size == SECRET_LENGTH) { "La clave guardada no tiene el tamaño que debe." }
            return MachineIdentity(Ed25519PrivateKeyParameters(secret, 0))
        }

        private fun newYear(year: Int): Time = Time(
            GregorianCalendar(TimeZone.getTimeZone("UTC")).run {
                clear()
                set(year, 0, 1)
                time
            },
        )
    }
}
