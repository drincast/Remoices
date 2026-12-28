using RemoteDevices.Adb.Wireless;
using RemoteDevices.Android.Wireless;

namespace RemoteDevices.Viewer.Tests;

/// <summary>Anota lo que la app pide y contesta lo que la prueba decida.</summary>
internal sealed class StubWireless : IWirelessConnector
{
    public IReadOnlyList<WirelessService> Services { get; set; } = [];

    public List<string> Calls { get; } = [];

    public bool IsFoundAfterPairing { get; set; } = true;

    public Exception? Error { get; set; }

    /// <summary>Si existe, la respuesta espera hasta que termine.</summary>
    public Task Wait { get; set; } = Task.CompletedTask;

    public Task<IReadOnlyList<WirelessService>> FindAsync(CancellationToken cancellation = default) => Task.FromResult(Services);

    public async Task<bool> PairAsync(string address, string code, CancellationToken cancellation = default)
    {
        await AnswerAsync($"pair {address} {code}", cancellation);
        return IsFoundAfterPairing;
    }

    public Task ConnectAsync(string address, CancellationToken cancellation = default) => AnswerAsync("connect " + address, cancellation);

    public Task DisconnectAsync(string serial, CancellationToken cancellation = default) => AnswerAsync("disconnect " + serial, cancellation);

    private async Task AnswerAsync(string call, CancellationToken cancellation)
    {
        Calls.Add(call);
        await Wait.WaitAsync(cancellation);
        if (Error is not null)
        {
            throw Error;
        }
    }
}
