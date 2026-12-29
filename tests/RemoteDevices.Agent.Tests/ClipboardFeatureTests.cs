using System.Collections.Concurrent;
using Microsoft.Extensions.Logging.Abstractions;
using RemoteDevices.Agent.Core.Clipboard;
using RemoteDevices.Link.Messages.Clipboard;
using RemoteDevices.Pc;

namespace RemoteDevices.Agent.Tests;

/// <summary>El portapapeles entre un visor y un agente de verdad, por la red local.</summary>
public sealed class ClipboardFeatureTests : IDisposable
{
    private readonly StubClipboardDevice _device = new();
    private readonly ConcurrentQueue<string> _heard = new();
    private readonly AgentFixture _agent;

    public ClipboardFeatureTests() => _agent = new AgentFixture(session => new ClipboardFeature(session, _device, NullLogger.Instance));

    public void Dispose() => _agent.Dispose();

    [Fact]
    public async Task Nothing_is_looked_at_nor_changed_until_it_is_shared()
    {
        using PcConnection pc = await OpenAsync(share: false);
        _device.Copy("secreto");
        await pc.Clipboard.WriteAsync(new ClipboardText("no"));

        pc.Clipboard.Share(true);
        await HeardAsync("Ready");

        Assert.Equal(("secreto", 0), (_device.Text, _device.Writes));
        _device.Copy("ahora sí");
        await HeardAsync("«ahora sí»");
        Assert.Equal(["Ready", "«ahora sí»"], _heard);
    }

    [Fact]
    public async Task A_text_goes_each_way_and_does_not_come_back()
    {
        using PcConnection pc = await OpenAsync();

        await pc.Clipboard.WriteAsync(new ClipboardText("de allá\ncon ñ"));
        await AgentFixture.EventuallyAsync(() => _device.Text == "de allá\ncon ñ");
        _device.Copy("de aquí\r\ncon €");
        _device.Copy("de aquí\r\ncon €");
        _device.Copy(string.Empty);
        _device.Copy("fin");

        await HeardAsync("«fin»");
        Assert.Equal(["Ready", "«de aquí\ncon €»", "«fin»"], _heard);
    }

    [Fact]
    public async Task Turning_it_off_stops_both_ways()
    {
        using PcConnection pc = await OpenAsync();

        pc.Clipboard.Share(false);
        await AgentFixture.EventuallyAsync(() => !_device.IsWatched);
        await pc.Clipboard.WriteAsync(new ClipboardText("tarde"));
        _device.Copy("secreto");
        pc.Clipboard.Share(true);
        await AgentFixture.EventuallyAsync(() => _heard.Count == 2);

        Assert.Equal(["Ready", "Ready"], _heard);
        Assert.Equal(0, _device.Writes);
    }

    [Fact]
    public async Task Says_what_could_not_be_shared()
    {
        using PcConnection pc = await OpenAsync();

        _device.Copy(new string('x', ClipboardText.MaximumBytes + 1));
        await HeardAsync("TooLong");
        _device.Change(ClipboardState.Unavailable);
        await HeardAsync("Unavailable");

        Assert.Equal(["Ready", "TooLong", "Unavailable"], _heard);
    }

    [Fact]
    public async Task The_clipboard_is_let_go_when_the_connection_ends()
    {
        PcConnection pc = await OpenAsync();
        Assert.True(_device.IsWatched);

        pc.Dispose();

        await AgentFixture.EventuallyAsync(() => !_device.IsWatched);
        _device.Copy("nadie lo oye");
    }

    private async Task<PcConnection> OpenAsync(bool share = true)
    {
        PcConnection pc = await _agent.ConnectAsync(listen: connection =>
        {
            connection.Clipboard.Copied += text => _heard.Enqueue($"«{text.Text}»");
            connection.Clipboard.StateChanged += state => _heard.Enqueue(state.ToString());
        });
        if (share)
        {
            pc.Clipboard.Share(true);
            await HeardAsync("Ready");
        }

        return pc;
    }

    private Task HeardAsync(string what) => AgentFixture.EventuallyAsync(() => _heard.Contains(what));
}
