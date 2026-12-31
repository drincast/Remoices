using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.Tls;
using Org.BouncyCastle.Tls.Crypto.Impl.BC;
using Remoices.Link.Transport;

namespace Remoices.Link.Tests;

/// <summary>Llama a la puerta quien no cumple las reglas. Quien decide siempre es el agente.</summary>
public sealed class TlsPolicyTests
{
    [Fact]
    public async Task Nobody_enters_without_a_certificate()
    {
        (Task<SecureChannel> agent, Socket socket) = await KnockAsync();
        using (socket)
        {
            Task visitor = Task.Run(
                () => new TlsClientProtocol(new NetworkStream(socket)).Connect(new Anonymous()), TestContext.Current.CancellationToken);

            LinkException refused = await Assert.ThrowsAsync<LinkException>(() => agent);

            Assert.Equal(LinkProblem.Protocol, refused.Problem);
            var alert = Assert.IsType<TlsFatalAlert>(refused.InnerException);
            Assert.Equal(AlertDescription.certificate_required, alert.AlertDescription);
            await visitor; // en TLS 1.3 el visitante cree que entró
        }
    }

    [Fact]
    public async Task Nobody_enters_with_an_old_version()
    {
        (Task<SecureChannel> agent, Socket socket) = await KnockAsync();
        using (socket)
        {
            await GreetWithSystemTlsAsync(socket, SslProtocols.Tls12);

            LinkException refused = await Assert.ThrowsAsync<LinkException>(() => agent);

            Assert.Equal(LinkProblem.Protocol, refused.Problem);
        }
    }

    [Fact]
    public async Task The_tls_of_the_system_does_not_enter_either()
    {
        (Task<SecureChannel> agent, Socket socket) = await KnockAsync();
        using (socket)
        {
            await GreetWithSystemTlsAsync(socket, SslProtocols.Tls13);
        }

        // Cada sistema se despide a su manera y alguno se calla sin colgar: por eso cuelga la prueba y no mira el motivo.
        await Assert.ThrowsAsync<LinkException>(() => agent);
    }

    private static async Task<(Task<SecureChannel> Agent, Socket Visitor)> KnockAsync()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        Task<Socket> accepted = listener.AcceptSocketAsync(TestContext.Current.CancellationToken).AsTask();
        Socket visitor = await Pair.DialAsync((IPEndPoint)listener.LocalEndpoint);
        Socket door = await accepted;
        return (Task.Run(() => SecureChannel.Accept(door, Pair.AgentIdentity), TestContext.Current.CancellationToken), visitor);
    }

    /// <summary>El TLS de .NET es ajeno a este programa. No lleva certificado.</summary>
    private static async Task GreetWithSystemTlsAsync(Socket socket, SslProtocols version)
    {
        await using var tls = new SslStream(new NetworkStream(socket), false, (_, certificate, _, _) => certificate is not null);
        try
        {
            await tls.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
            {
                TargetHost = "agent",
                EnabledSslProtocols = version,
            }, TestContext.Current.CancellationToken);
        }
        catch (Exception error) when (error is AuthenticationException or IOException)
        {
            // Lo normal es que no se entiendan.
        }
    }

    /// <summary>Cumple todo lo que pide el agente, menos decir quién es.</summary>
    private sealed class Anonymous() : AbstractTlsClient(new BcTlsCrypto(new SecureRandom()))
    {
        public override TlsAuthentication GetAuthentication() => new NoCertificate();

        protected override ProtocolVersion[] GetSupportedVersions() => LinkTls.Versions;

        protected override int[] GetSupportedCipherSuites() => LinkTls.CipherSuites;

        protected override IList<SignatureAndHashAlgorithm> GetSupportedSignatureAlgorithms() => LinkTls.Signatures;
    }

    private sealed class NoCertificate : TlsAuthentication
    {
        public void NotifyServerCertificate(TlsServerCertificate serverCertificate)
        {
        }

        public TlsCredentials? GetClientCredentials(CertificateRequest certificateRequest) => null;
    }
}
