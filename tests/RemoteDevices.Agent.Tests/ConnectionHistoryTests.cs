using RemoteDevices.Agent.Core;

namespace RemoteDevices.Agent.Tests;

public sealed class ConnectionHistoryTests : IDisposable
{
    private readonly TempFolder _folder = new();

    private string File => _folder.File("history.jsonl");

    [Fact]
    public void Is_kept_between_runs_newest_first()
    {
        var history = new ConnectionHistory(File, TimeProvider.System);
        history.Add(HistoryEvent.Connected, "Sala", "192.168.1.20");
        history.Add(HistoryEvent.Disconnected, "Sala", "192.168.1.20", TimeSpan.FromMinutes(3));

        IReadOnlyList<HistoryEntry> read = new ConnectionHistory(File, TimeProvider.System).Latest(10);

        Assert.Equal([HistoryEvent.Disconnected, HistoryEvent.Connected], read.Select(e => e.Event));
        Assert.Equal(TimeSpan.FromMinutes(3), read[0].Duration);
    }

    [Fact]
    public void A_broken_line_does_not_lose_the_rest()
    {
        var history = new ConnectionHistory(File, TimeProvider.System);
        history.Add(HistoryEvent.Paired, "Sala", null);
        System.IO.File.AppendAllText(File, "{\"At\":\"20");

        Assert.Single(new ConnectionHistory(File, TimeProvider.System).Latest(10));
    }

    [Fact]
    public void Knocking_without_stopping_leaves_one_line()
    {
        var history = new ConnectionHistory(File, TimeProvider.System);
        history.Add(HistoryEvent.Connected, "Sala", null);

        for (int turn = 0; turn < 2000; turn++)
        {
            history.Add(HistoryEvent.Refused, "x", "10.0.0.1");
        }

        Assert.Equal(2, System.IO.File.ReadAllLines(File).Length);
    }

    [Fact]
    public void Does_not_grow_forever()
    {
        var history = new ConnectionHistory(File, TimeProvider.System);

        for (int turn = 0; turn < 1200; turn++)
        {
            history.Add(HistoryEvent.Connected, $"PC {turn}", null);
        }

        Assert.InRange(System.IO.File.ReadAllLines(File).Length, 500, 1000);
        Assert.Equal("PC 1199", history.Latest(1)[0].Name);
    }

    public void Dispose() => _folder.Dispose();
}
