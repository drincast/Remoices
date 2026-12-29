package remotedevices.link.transport

import org.bouncycastle.asn1.x509.SubjectPublicKeyInfo
import org.bouncycastle.tls.AbstractTlsClient
import org.bouncycastle.tls.AbstractTlsServer
import org.bouncycastle.tls.AlertDescription
import org.bouncycastle.tls.Certificate
import org.bouncycastle.tls.CertificateEntry
import org.bouncycastle.tls.CertificateRequest
import org.bouncycastle.tls.CipherSuite
import org.bouncycastle.tls.ProtocolVersion
import org.bouncycastle.tls.SignatureAndHashAlgorithm
import org.bouncycastle.tls.TlsAuthentication
import org.bouncycastle.tls.TlsContext
import org.bouncycastle.tls.TlsCredentialedSigner
import org.bouncycastle.tls.TlsCredentials
import org.bouncycastle.tls.TlsFatalAlert
import org.bouncycastle.tls.TlsServerCertificate
import org.bouncycastle.tls.TlsUtils
import org.bouncycastle.tls.crypto.TlsCryptoParameters
import org.bouncycastle.tls.crypto.impl.bc.BcDefaultTlsCredentialedSigner
import org.bouncycastle.tls.crypto.impl.bc.BcTlsCrypto
import remotedevices.link.identity.MachineIdentity
import remotedevices.link.identity.PeerId
import java.security.SecureRandom
import java.util.Vector

/** Lo que el acuerdo de cifrado averigua del otro lado. */
internal class TlsFacts {
    var peer: PeerId? = null
    var binding: ByteArray? = null
}

/**
 * Reglas del cifrado, las mismas en los dos lados y en los dos lenguajes: solo TLS 1.3, dos cifrados y firmas Ed25519.
 * Se usa el TLS de BouncyCastle y no el de Android para que sea igual en cualquier versión del sistema y para poder pedir
 * el valor que ata el emparejamiento a la conexión.
 */
internal object LinkTls {
    private const val BINDING_LABEL = "EXPORTER-RemoteDevices-pairing-v1"

    private const val BINDING_LENGTH = 32

    /** Tamaño de sobra para un certificado propio; lo que pase de aquí no es de este programa. */
    const val MAXIMUM_HANDSHAKE_MESSAGE = 4096

    val versions: Array<ProtocolVersion> get() = ProtocolVersion.TLSv13.only()

    val cipherSuites get() = intArrayOf(CipherSuite.TLS_AES_128_GCM_SHA256, CipherSuite.TLS_CHACHA20_POLY1305_SHA256)

    val signatures get() = Vector<SignatureAndHashAlgorithm>().apply { add(SignatureAndHashAlgorithm.ed25519) }

    fun newCrypto() = BcTlsCrypto(SecureRandom())

    fun sign(context: TlsContext, crypto: BcTlsCrypto, identity: MachineIdentity, requestContext: ByteArray): TlsCredentialedSigner {
        val entry = CertificateEntry(crypto.createCertificate(identity.certificate), null)
        return BcDefaultTlsCredentialedSigner(
            TlsCryptoParameters(context),
            crypto,
            identity.privateKey,
            Certificate(requestContext, arrayOf(entry)),
            SignatureAndHashAlgorithm.ed25519,
        )
    }

    /** Toma la huella del certificado. Que el otro tenga la clave lo comprueba TLS justo después. */
    fun identify(certificate: Certificate?): PeerId {
        if (certificate == null || certificate.length != 1) throw TlsFatalAlert(AlertDescription.certificate_required)
        try {
            val parsed = org.bouncycastle.asn1.x509.Certificate.getInstance(certificate.getCertificateAt(0).encoded)
            val key: SubjectPublicKeyInfo = parsed.subjectPublicKeyInfo
            return PeerId.fromPublicKey(key.getEncoded("DER"))
        } catch (error: IllegalArgumentException) {
            throw TlsFatalAlert(AlertDescription.bad_certificate, error)
        }
    }

    fun bind(context: TlsContext): ByteArray = context.exportKeyingMaterial(BINDING_LABEL, null, BINDING_LENGTH)
}

internal class LinkTlsClient(private val identity: MachineIdentity) : AbstractTlsClient(LinkTls.newCrypto()) {
    val facts = TlsFacts()

    override fun getAuthentication(): TlsAuthentication = object : TlsAuthentication {
        override fun notifyServerCertificate(serverCertificate: TlsServerCertificate) {
            facts.peer = LinkTls.identify(serverCertificate.certificate)
        }

        override fun getClientCredentials(certificateRequest: CertificateRequest): TlsCredentials =
            LinkTls.sign(context, crypto as BcTlsCrypto, identity, certificateRequest.certificateRequestContext)
    }

    override fun notifyHandshakeComplete() {
        super.notifyHandshakeComplete()
        facts.binding = LinkTls.bind(context)
    }

    override fun getMaxHandshakeMessageSize() = LinkTls.MAXIMUM_HANDSHAKE_MESSAGE

    override fun getSupportedVersions(): Array<ProtocolVersion> = LinkTls.versions

    override fun getSupportedCipherSuites(): IntArray = LinkTls.cipherSuites

    override fun getSupportedSignatureAlgorithms(): Vector<*> = LinkTls.signatures
}

internal class LinkTlsServer(private val identity: MachineIdentity) : AbstractTlsServer(LinkTls.newCrypto()) {
    val facts = TlsFacts()

    override fun getCredentials(): TlsCredentials =
        LinkTls.sign(context, crypto as BcTlsCrypto, identity, TlsUtils.EMPTY_BYTES)

    override fun getCertificateRequest() = CertificateRequest(TlsUtils.EMPTY_BYTES, LinkTls.signatures, null, null)

    override fun notifyClientCertificate(clientCertificate: Certificate?) {
        facts.peer = LinkTls.identify(clientCertificate)
    }

    override fun notifyHandshakeComplete() {
        super.notifyHandshakeComplete()
        facts.binding = LinkTls.bind(context)
    }

    override fun getMaxHandshakeMessageSize() = LinkTls.MAXIMUM_HANDSHAKE_MESSAGE

    override fun getSupportedVersions(): Array<ProtocolVersion> = LinkTls.versions

    override fun getSupportedCipherSuites(): IntArray = LinkTls.cipherSuites
}
