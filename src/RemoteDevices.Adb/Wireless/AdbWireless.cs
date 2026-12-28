using RemoteDevices.Adb.Protocol;

namespace RemoteDevices.Adb.Wireless;

/// <inheritdoc cref="IAdbWireless"/>
/// <remarks>adb contesta OKAY aunque falle: el resultado solo está en el texto.</remarks>
public sealed class AdbWireless(AdbEndpoint endpoint) : IAdbWireless
{
    private const string Paired = "Successfully paired to ";

    public async Task<IReadOnlyList<WirelessService>> FindAsync(CancellationToken cancellation = default) =>
        WirelessService.Parse(await AskAsync("host:mdns:services", cancellation).ConfigureAwait(false));

    public async Task<string> PairAsync(string address, string code, CancellationToken cancellation = default)
    {
        string answer = await AskAsync($"host:pair:{code}:{address}", cancellation).ConfigureAwait(false);
        if (!answer.StartsWith(Paired, StringComparison.Ordinal))
        {
            throw Explain(answer);
        }

        // "Successfully paired to 192.168.1.5:37001 [guid=adb-SERIE-abc123]"
        const string mark = "[guid=";
        int start = answer.IndexOf(mark, StringComparison.Ordinal);
        return start < 0 ? string.Empty : answer[(start + mark.Length)..].TrimEnd(']', '\n');
    }

    public async Task ConnectAsync(string target, CancellationToken cancellation = default)
    {
        string answer = await AskAsync("host:connect:" + target, cancellation).ConfigureAwait(false);
        if (!answer.StartsWith("connected to ", StringComparison.Ordinal)
            && !answer.StartsWith("already connected to ", StringComparison.Ordinal))
        {
            throw Explain(answer);
        }
    }

    public Task DisconnectAsync(string serial, CancellationToken cancellation = default) =>
        AskAsync("host:disconnect:" + serial, cancellation);

    private static WirelessException Explain(string answer)
    {
        WirelessProblem problem = answer switch
        {
            _ when Mentions("Wrong password") => WirelessProblem.WrongCode,
            _ when Mentions("failed to authenticate") => WirelessProblem.NotPaired,
            _ when Mentions("Unable to start pairing client") || Mentions("failed to connect") || Mentions("failed to resolve") =>
                WirelessProblem.Unreachable,
            _ => WirelessProblem.Other,
        };
        return new WirelessException(problem, answer);

        bool Mentions(string text) => answer.Contains(text, StringComparison.OrdinalIgnoreCase);
    }

    private async Task<string> AskAsync(string service, CancellationToken cancellation)
    {
        using AdbSocket socket = await AdbSocket.ConnectAsync(endpoint, cancellation).ConfigureAwait(false);
        await socket.RequestAsync(service, cancellation).ConfigureAwait(false);
        return await socket.ReadTextAsync(cancellation).ConfigureAwait(false);
    }
}
