using System.Collections.Concurrent;
using System.Text;
using Microsoft.Extensions.Logging;
using RemoteDevices.Agent.Core;
using RemoteDevices.Agent.Core.Files;
using RemoteDevices.Link;
using RemoteDevices.Link.Files;
using RemoteDevices.Link.Messages.Files;
using RemoteDevices.Pc;

namespace RemoteDevices.Agent.Tests;

/// <summary>Archivos entre un visor y un agente de verdad, y lo que el agente cuenta de ellos.</summary>
public sealed class AgentFilesTests : IDisposable
{
    private readonly TempFolder _agentFolder = new();
    private readonly TempFolder _viewerFolder = new();
    private readonly MemoryLog _log = new();
    private readonly Person _person = new();
    private readonly AgentFixture _agent;
    private AgentFiles? _files;

    public AgentFilesTests()
    {
        _agent = new AgentFixture(session => _files!.Open(session));
        _files = new AgentFiles(new ReceivedFolder(_agentFolder.Path), _agent.Peers, _agent.History, _log);
    }

    private static CancellationToken Limit => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _agent.Dispose();
        _agentFolder.Dispose();
        _viewerFolder.Dispose();
    }

    [Fact]
    public async Task Keeps_what_the_viewer_sends_and_tells_it_once_per_connection()
    {
        await File.WriteAllTextAsync(_agentFolder.File("notas.txt"), "la mía", Limit);
        using PcConnection pc = await OpenAsync();

        Assert.Equal("notas (1).txt", await SendAsync(pc, "notas.txt", "la otra"));
        Assert.Equal(".._b.txt", await SendAsync(pc, "../b.txt", "b"));

        Assert.Equal("la mía", await File.ReadAllTextAsync(_agentFolder.File("notas.txt"), Limit));
        Assert.Equal("la otra", await File.ReadAllTextAsync(_agentFolder.File("notas (1).txt"), Limit));
        Assert.Equal(3, Directory.GetFiles(_agentFolder.Path).Length);
        await AgentFixture.EventuallyAsync(() => _files!.Status == AgentText.Received(".._b.txt", _agentFolder.Path));
        Assert.Single(_agent.Events(), what => what == HistoryEvent.ReceivedFiles);
        Assert.DoesNotContain(_log.Lines, line => line.Contains("notas", StringComparison.Ordinal) || line.Contains("b.txt", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Sends_several_in_order_and_the_other_side_decides()
    {
        using PcConnection pc = await OpenAsync();
        string[] names = ["uno.txt", "dos.txt", "tres.txt"];
        foreach (string name in names)
        {
            await File.WriteAllTextAsync(_agentFolder.File(name), name, Limit);
        }

        _person.Refuses = "dos.txt";
        foreach (string name in names)
        {
            _files!.Send(_agentFolder.File(name));
        }

        await AgentFixture.EventuallyAsync(() => _files!.Status == AgentText.Sent("tres.txt", "Visor"));
        Assert.Equal(["uno.txt", "no dos.txt", "tres.txt"], _person.Told);
        Assert.Equal("tres.txt", await File.ReadAllTextAsync(_viewerFolder.File("tres.txt"), Limit));
        Assert.Single(_agent.Events(), what => what == HistoryEvent.SentFiles);
        Assert.DoesNotContain(_log.Lines, line => line.Contains(".txt", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Tells_what_was_not_sent()
    {
        using PcConnection pc = await OpenAsync();
        _files!.Send(_agentFolder.File("no existe"));
        await AgentFixture.EventuallyAsync(() => _files.Status == AgentText.Unreadable("no existe"));

        await File.WriteAllTextAsync(_agentFolder.File("a.txt"), "a", Limit);
        _person.Refuses = "a.txt";
        _files.Send(_agentFolder.File("a.txt"));
        await AgentFixture.EventuallyAsync(() => _files.Status == AgentText.NotSent("a.txt", "Visor", FileProblem.Declined));

        _person.Refuses = null;
        _person.Thinks = new TaskCompletionSource().Task;
        _files.Send(_agentFolder.File("a.txt"));
        await AgentFixture.EventuallyAsync(() => _files.Status == AgentText.WaitingFor("a.txt", "Visor"));
        _agent.Host.Cut();
        await AgentFixture.EventuallyAsync(() => _files.Status == AgentText.NotSent("a.txt", "Visor", null));
        Assert.DoesNotContain(HistoryEvent.SentFiles, _agent.Events());

        _files.Send(_agentFolder.File("a.txt")); // ya no hay nadie
    }

    [Fact]
    public async Task A_viewer_that_does_not_take_files_refuses_them()
    {
        using PcConnection pc = await _agent.ConnectAsync();
        await File.WriteAllTextAsync(_agentFolder.File("a.txt"), "a", Limit);

        await AgentFixture.EventuallyAsync(() => _agent.Notice.Showing is not null);
        _files!.Send(_agentFolder.File("a.txt"));

        await AgentFixture.EventuallyAsync(() => _files.Status == AgentText.NotSent("a.txt", "Visor", FileProblem.Declined));
    }

    [Fact]
    public async Task Nothing_is_left_half_way_when_the_connection_is_cut()
    {
        using PcConnection pc = await OpenAsync();
        var endless = new SlowStream();
        Task<string> sending = pc.Files.SendAsync("grande.bin", endless, 100_000_000, null, Limit);
        await AgentFixture.EventuallyAsync(() => Directory.GetFiles(_agentFolder.Path).Length == 1);

        _agent.Host.Cut();

        await Assert.ThrowsAsync<LinkException>(() => sending);
        await AgentFixture.EventuallyAsync(() => Directory.GetFiles(_agentFolder.Path).Length == 0);
        await AgentFixture.EventuallyAsync(() => _files!.Status == AgentText.NotReceived("grande.bin", null));
    }

    private static Task<string> SendAsync(PcConnection pc, string name, string content)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(content);
        return pc.Files.SendAsync(name, new MemoryStream(bytes), bytes.Length, null, Limit);
    }

    private Task<PcConnection> OpenAsync() =>
        _agent.ConnectAsync(listen: pc => pc.Files.Receive(new ReceivedFolder(_viewerFolder.Path), _person));

    /// <summary>Quien usa el visor.</summary>
    private sealed class Person : IFileReception
    {
        public string? Refuses { get; set; }

        public Task Thinks { get; set; } = Task.CompletedTask;

        public ConcurrentQueue<string> Told { get; } = new();

        public async Task<bool> AcceptAsync(string name, long size, CancellationToken withdrawn)
        {
            await Thinks.WaitAsync(withdrawn);
            if (name == Refuses)
            {
                Told.Enqueue($"no {name}");
            }

            return name != Refuses;
        }

        public void Advanced(long bytes)
        {
        }

        public void Saved(string name) => Told.Enqueue(name);

        public void Stopped(FileProblem? problem)
        {
        }
    }

    /// <summary>Da un poco y se queda esperando.</summary>
    private sealed class SlowStream : MemoryStream
    {
        private int _given;

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_given++ > 2)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            return buffer.Length;
        }
    }

    private sealed class MemoryLog : ILogger
    {
        public ConcurrentQueue<string> Lines { get; } = new();

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Lines.Enqueue(formatter(state, exception) + exception);
    }
}
