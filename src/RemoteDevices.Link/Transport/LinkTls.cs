using Org.BouncyCastle.Security;
using Org.BouncyCastle.Tls;
using Org.BouncyCastle.Tls.Crypto;
using Org.BouncyCastle.Tls.Crypto.Impl.BC;
using RemoteDevices.Link.Identity;

namespace RemoteDevices.Link.Transport;

/// <summary>Lo que se sabe de la conexión cuando termina de acordarse el cifrado.</summary>
internal sealed class TlsFacts
{
    public PeerId? Peer { get; set; }

    public byte[]? Binding { get; set; }
}

/// <summary>
/// Reglas comunes de los dos lados: solo TLS 1.3, solo cifrados con autenticación y solo claves Ed25519. Al no aceptar
/// nada más antiguo no hay a qué rebajar la conexión.
/// </summary>
internal static class LinkTls
{
    private const string BindingLabel = "EXPORTER-RemoteDevices-pairing-v1";

    private const int BindingLength = 32;

    // Tamaño de sobra para un certificado propio; lo que pase de aquí no es de este programa.
    public const int MaxHandshakeMessage = 4096;

    public static readonly ProtocolVersion[] Versions = ProtocolVersion.TLSv13.Only();

    public static readonly int[] CipherSuites =
        [CipherSuite.TLS_AES_128_GCM_SHA256, CipherSuite.TLS_CHACHA20_POLY1305_SHA256];

    public static readonly IList<SignatureAndHashAlgorithm> Signatures = [SignatureAndHashAlgorithm.ed25519];

    public static BcTlsCrypto NewCrypto() => new(new SecureRandom());

    public static TlsCredentialedSigner Sign(TlsContext context, BcTlsCrypto crypto, MachineIdentity identity, byte[] requestContext) =>
        new BcDefaultTlsCredentialedSigner(
            new TlsCryptoParameters(context),
            crypto,
            identity.PrivateKey,
            new Certificate(requestContext, [new CertificateEntry(crypto.CreateCertificate(identity.Certificate), null)]),
            SignatureAndHashAlgorithm.ed25519);

    /// <summary>Toma la huella del certificado. Que el otro tenga la clave lo comprueba TLS justo después.</summary>
    public static PeerId Identify(Certificate? certificate)
    {
        if (certificate is not { Length: 1 })
        {
            throw new TlsFatalAlert(AlertDescription.certificate_required);
        }

        try
        {
            byte[] encoded = certificate.GetCertificateAt(0).GetEncoded();
            var parsed = new Org.BouncyCastle.X509.X509Certificate(encoded);
            return PeerId.FromPublicKey(parsed.CertificateStructure.SubjectPublicKeyInfo.GetDerEncoded());
        }
        catch (Exception error) when (error is ArgumentException or GeneralSecurityException or InvalidOperationException)
        {
            throw new TlsFatalAlert(AlertDescription.bad_certificate, error);
        }
    }

    public static byte[] Bind(TlsContext context) => context.ExportKeyingMaterial(BindingLabel, null, BindingLength);
}

internal sealed class LinkTlsServer(MachineIdentity identity) : AbstractTlsServer(LinkTls.NewCrypto())
{
    public TlsFacts Session { get; } = new();

    public override TlsCredentials GetCredentials() =>
        LinkTls.Sign(m_context, (BcTlsCrypto)Crypto, identity, TlsUtilities.EmptyBytes);

    public override CertificateRequest GetCertificateRequest() =>
        new(TlsUtilities.EmptyBytes, LinkTls.Signatures, null, null);

    public override void NotifyClientCertificate(Certificate clientCertificate) =>
        Session.Peer = LinkTls.Identify(clientCertificate);

    public override void NotifyHandshakeComplete()
    {
        base.NotifyHandshakeComplete();
        Session.Binding = LinkTls.Bind(m_context);
    }

    public override int GetMaxHandshakeMessageSize() => LinkTls.MaxHandshakeMessage;

    protected override ProtocolVersion[] GetSupportedVersions() => LinkTls.Versions;

    protected override int[] GetSupportedCipherSuites() => LinkTls.CipherSuites;
}

internal sealed class LinkTlsClient(MachineIdentity identity) : AbstractTlsClient(LinkTls.NewCrypto())
{
    public TlsFacts Session { get; } = new();

    public override TlsAuthentication GetAuthentication() => new Authentication(this);

    public override void NotifyHandshakeComplete()
    {
        base.NotifyHandshakeComplete();
        Session.Binding = LinkTls.Bind(m_context);
    }

    public override int GetMaxHandshakeMessageSize() => LinkTls.MaxHandshakeMessage;

    protected override ProtocolVersion[] GetSupportedVersions() => LinkTls.Versions;

    protected override int[] GetSupportedCipherSuites() => LinkTls.CipherSuites;

    protected override IList<SignatureAndHashAlgorithm> GetSupportedSignatureAlgorithms() => LinkTls.Signatures;

    private sealed class Authentication(LinkTlsClient owner) : TlsAuthentication
    {
        public void NotifyServerCertificate(TlsServerCertificate serverCertificate) =>
            owner.Session.Peer = LinkTls.Identify(serverCertificate.Certificate);

        public TlsCredentials GetClientCredentials(CertificateRequest certificateRequest) =>
            LinkTls.Sign(owner.m_context, (BcTlsCrypto)owner.Crypto, owner._identity, certificateRequest.GetCertificateRequestContext());
    }

    private readonly MachineIdentity _identity = identity;
}
