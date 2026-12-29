using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using RemoteDevices.Link.Transport;

namespace RemoteDevices.Link.Tests;

/// <summary>El TLS de .NET, ajeno a este programa, llama a la puerta. Comprueba las reglas y de paso que se entienden.</summary>
public sealed class TlsPolicyTests
{
    [Theory]
    [InlineData(SslProtocols.Tls13)]
    [InlineData(SslProtocols.Tls12)]
    public async Task Nobody_enters_without_a_certificate_or_with_an_old_version(SslProtocols version)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        Task<SecureChannel> agent = Task.Run(
            async () => SecureChannel.Accept(await listener.AcceptSocketAsync(), Pair.AgentIdentity), TestContext.Current.CancellationToken);
        using Socket socket = await Pair.DialAsync((IPEndPoint)listener.LocalEndpoint);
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
            // En TLS 1.3 el visitante puede creer que entró; quien decide es el agente.
        }

        LinkException refused = await Assert.ThrowsAsync<LinkException>(() => agent);
        Assert.Equal(LinkProblem.Protocol, refused.Problem);
    }
}
