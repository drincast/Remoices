using System.Collections.Concurrent;
using System.Security.Cryptography;
using RemoteDevices.Link.Files;
using RemoteDevices.Link.Messages;
using RemoteDevices.Link.Messages.Files;
using RemoteDevices.Link.Transport;

namespace RemoteDevices.Link.Tests;

/// <summary>Archivos de un lado al otro, por la red local y con el cifrado de verdad.</summary>
public sealed class FileTransferTests : IDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private readonly TempFolder _folder = new();

    private static CancellationToken Test => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Dispose();

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(FileChunk.MaximumBytes)]
    [InlineData((20 * FileChunk.MaximumBytes) + 7)]
    public async Task Arrives_whole(int size)
    {
        await using Link link = await OpenAsync();
        byte[] content = RandomNumberGenerator.GetBytes(size);
        var progress = new List<long>();

        string saved = await link.SendAsync("año 1.bin", content, new Direct(progress.Add));

        Assert.Equal("año 1.bin", saved);
        Assert.Equal(content, await File.ReadAllBytesAsync(_folder.File("año 1.bin"), Test));
        Assert.Equal(progress.Order(), progress);
        Assert.Equal(["año 1.bin"], Files());
        Assert.Equal(["ask año 1.bin", "saved año 1.bin"], link.Reception.Told);
    }

    [Fact]
    public async Task Never_replaces_a_file_that_is_already_there()
    {
        await using Link link = await OpenAsync();
        await File.WriteAllTextAsync(_folder.File("nota.txt"), "la mía", Test);

        Assert.Equal("nota (1).txt", await link.SendAsync("nota.txt", "otra"u8.ToArray()));
        Assert.Equal("nota (2).txt", await link.SendAsync("nota.txt", "más"u8.ToArray()));

        Assert.Equal("la mía", await File.ReadAllTextAsync(_folder.File("nota.txt"), Test));
        Assert.Equal(["nota (1).txt", "nota (2).txt", "nota.txt"], Files());
    }

    [Fact]
    public async Task A_name_cannot_leave_the_folder()
    {
        string inside = Directory.CreateDirectory(_folder.File("dentro")).FullName;
        await using Link link = await OpenAsync(inside);

        // El que envía ya limpia el nombre, así que se le habla al que recibe directamente.
        link.IsHostile = true;
        link.From.Post(MessageType.FileOffer, new FileOffer(1, "../../fuera.txt", 1).Write());
        await link.ToldAsync("ask .._.._fuera.txt");
        await link.From.SendAsync(MessageType.FileChunk, FileChunk.Header(1), new byte[1], SendPriority.Bulk);
        await link.ToldAsync("saved .._.._fuera.txt");

        Assert.Equal([".._.._fuera.txt"], Directory.GetFiles(inside).Select(Path.GetFileName));
        Assert.Empty(Files());
    }

    [Fact]
    public async Task Nothing_is_left_when_the_sender_gives_up_and_the_next_one_arrives()
    {
        await using Link link = await OpenAsync();
        using var stop = new CancellationTokenSource();
        var endless = new SlowStream(stop, after: 5 * FileChunk.MaximumBytes);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => link.Sender.SendAsync("grande.bin", endless, 50_000_000, null, stop.Token));
        Assert.Equal("chico.txt", await link.SendAsync("chico.txt", "hola"u8.ToArray()));

        Assert.Equal(["chico.txt"], Files());
        Assert.Equal(["ask grande.bin", "stopped ", "ask chico.txt", "saved chico.txt"], link.Reception.Told);
    }

    [Fact]
    public async Task Nothing_is_left_when_the_connection_is_cut()
    {
        await using Link link = await OpenAsync();
        using var stop = new CancellationTokenSource();
        var endless = new SlowStream(stop, after: int.MaxValue);
        Task sending = link.Sender.SendAsync("grande.bin", endless, 1L << 30, null, stop.Token);
        await EventuallyAsync(() => Files().Length == 1);
        Assert.EndsWith(".incompleto", Files()[0], StringComparison.Ordinal);

        link.To.Close();
        link.Receiver.Dispose();

        await Assert.ThrowsAsync<LinkException>(() => sending.WaitAsync(Patience, Test));
        await link.Receiver.Work.WaitAsync(Patience, Test);
        Assert.Empty(Files());
    }

    [Fact]
    public async Task The_person_can_say_no_and_the_connection_goes_on()
    {
        await using Link link = await OpenAsync();
        link.Reception.Accepts = false;

        FileRefusedException no = await Assert.ThrowsAsync<FileRefusedException>(() => link.SendAsync("x.txt", [1]));
        Assert.Equal(FileProblem.Declined, no.Problem);

        link.Reception.Accepts = true;
        Assert.Equal("x.txt", await link.SendAsync("x.txt", [1]));
    }

    [Fact]
    public async Task Says_when_it_does_not_fit_or_cannot_be_saved()
    {
        await using Link link = await OpenAsync();
        FileRefusedException full = await Assert.ThrowsAsync<FileRefusedException>(
            () => link.Sender.SendAsync("enorme.bin", Stream.Null, long.MaxValue - 1, null, Test));
        Assert.Equal(FileProblem.NoSpace, full.Problem);

        string notFolder = _folder.File("ocupado");
        await File.WriteAllTextAsync(notFolder, "", Test);
        await using Link broken = await OpenAsync(notFolder);
        FileRefusedException failed = await Assert.ThrowsAsync<FileRefusedException>(() => broken.SendAsync("x.txt", [1]));
        Assert.Equal(FileProblem.Failed, failed.Problem);
    }

    [Fact]
    public async Task A_file_that_shrinks_while_it_is_read_is_abandoned()
    {
        await using Link link = await OpenAsync();

        await Assert.ThrowsAsync<EndOfStreamException>(
            () => link.Sender.SendAsync("x.bin", new MemoryStream(new byte[10]), 100, null, Test));

        await link.ToldAsync("stopped ");
        Assert.Empty(Files());
    }

    /// <summary>Lo que haría un PC emparejado con un programa cambiado.</summary>
    [Theory]
    [InlineData("chunk without offer")]
    [InlineData("chunk before yes")]
    [InlineData("more than said")]
    [InlineData("faster than agreed")]
    [InlineData("two at once")]
    [InlineData("same number")]
    [InlineData("cancel from the future")]
    public async Task A_sender_that_breaks_the_rules_is_cut_off_and_leaves_nothing(string how)
    {
        await using Link link = await OpenAsync();
        link.Reception.Accepts = how == "chunk before yes" ? null : true;
        LinkSession from = link.From;
        link.IsHostile = how != "same number";
        byte[] block = new byte[FileChunk.MaximumBytes];
        switch (how)
        {
            case "chunk without offer":
                Chunk(1, block);
                break;
            case "chunk before yes":
                from.Post(MessageType.FileOffer, new FileOffer(1, "a", 100_000).Write());
                Chunk(1, block);
                break;
            case "more than said":
                from.Post(MessageType.FileOffer, new FileOffer(1, "a", 10).Write());
                await link.ToldAsync("ask a");
                await EventuallyAsync(() => Files().Length == 1);
                Chunk(1, block);
                break;
            case "faster than agreed":
                from.Post(MessageType.FileOffer, new FileOffer(1, "a", 1L << 30).Write());
                await EventuallyAsync(() => Files().Length == 1);
                link.Reception.Slow.Reset();
                for (int index = 0; index < 40; index++)
                {
                    Chunk(1, block);
                }

                break;
            case "two at once":
                from.Post(MessageType.FileOffer, new FileOffer(1, "a", 10).Write());
                from.Post(MessageType.FileOffer, new FileOffer(2, "b", 10).Write());
                break;
            case "same number":
                await link.SendAsync("a", [1]);
                from.Post(MessageType.FileOffer, new FileOffer(1, "a", 1).Write());
                File.Delete(_folder.File("a"));
                break;
            default:
                from.Post(MessageType.FileCancel, new FileCancel(3).Write());
                break;
        }

        Assert.Equal(LinkProblem.Protocol, (await link.To.Ended.WaitAsync(Patience, Test)).Problem);
        link.Reception.Slow.Set();
        link.Receiver.Dispose();
        await link.Receiver.Work.WaitAsync(Patience, Test);
        Assert.Empty(Files());

        void Chunk(int id, byte[] data) => from.SendAsync(MessageType.FileChunk, FileChunk.Header(id), data, SendPriority.Control)
            .ContinueWith(sent => sent.Exception, TaskScheduler.Default);
    }

    /// <summary>Lo que haría quien recibe con un programa cambiado.</summary>
    [Theory]
    [InlineData("more than sent")]
    [InlineData("backwards")]
    [InlineData("saved too soon")]
    [InlineData("unknown")]
    public async Task A_receiver_that_breaks_the_rules_is_cut_off(string how)
    {
        await using Link link = await OpenAsync();
        link.Reception.Accepts = null; // el de verdad no contesta nada
        Task sending = link.Sender.SendAsync("a", new MemoryStream(new byte[100]), 100, null, Test);
        await link.ToldAsync("ask a");
        LinkSession to = link.To;
        link.IsHostileReceiver = true;
        switch (how)
        {
            case "more than sent":
                to.Post(MessageType.FileReceived, new FileReceived(1, 101).Write());
                break;
            case "backwards":
                to.Post(MessageType.FileReceived, new FileReceived(1, 0).Write());
                to.Post(MessageType.FileReceived, new FileReceived(1, 0).Write());
                break;
            case "saved too soon":
                to.Post(MessageType.FileSaved, new FileSaved(1, "a").Write());
                break;
            default:
                to.Post(MessageType.FileRefuse, new FileRefuse(9, FileProblem.Declined).Write());
                break;
        }

        await Assert.ThrowsAsync<LinkException>(() => sending.WaitAsync(Patience, Test));
        Assert.Equal(LinkProblem.Protocol, (await link.From.Ended.WaitAsync(Patience, Test)).Problem);
    }

    private static async Task EventuallyAsync(Func<bool> condition)
    {
        for (int turn = 0; turn < 400 && !condition(); turn++)
        {
            await Task.Delay(25, Test);
        }

        Assert.True(condition());
    }

    private async Task<Link> OpenAsync(string? folder = null) => new(await Pair.OpenAsync(), new ReceivedFolder(folder ?? _folder.Path));

    private string[] Files() => [.. Directory.GetFiles(_folder.Path).Select(path => Path.GetFileName(path)!).Order(StringComparer.Ordinal)];

    private sealed class Link : IAsyncDisposable
    {
        private readonly Pair _pair;

        public Link(Pair pair, ReceivedFolder folder)
        {
            _pair = pair;
            (From, To) = (new LinkSession(pair.Viewer), new LinkSession(pair.Agent));
            (Sender, Receiver) = (new FileSender(From), new FileReceiver(To, folder, Reception));
            To.Start(message => Assert.True(IsHostileReceiver || Receiver.Handle(message)));
            From.Start(message => Assert.True(IsHostile || Sender.Handle(message)));
        }

        public LinkSession From { get; }

        public LinkSession To { get; }

        public FileSender Sender { get; }

        /// <summary>Quien envía manda lo que quiere, sin usar <see cref="Sender"/> ni hacer caso de lo que le contestan.</summary>
        public bool IsHostile { get; set; }

        /// <summary>Lo mismo con quien recibe.</summary>
        public bool IsHostileReceiver { get; set; }

        public FileReceiver Receiver { get; }

        public Reception Reception { get; } = new();

        public Task<string> SendAsync(string name, byte[] content, IProgress<long>? progress = null) =>
            Sender.SendAsync(name, new MemoryStream(content), content.Length, progress, Test).WaitAsync(Patience, Test);

        public Task ToldAsync(string what) => EventuallyAsync(() => Reception.Told.Contains(what));

        public async ValueTask DisposeAsync()
        {
            Receiver.Dispose();
            await Receiver.Work.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            From.Dispose();
            To.Dispose();
            _pair.Dispose();
        }
    }

    private sealed class Reception : IFileReception
    {
        /// <summary>Null si la persona no contesta.</summary>
        public bool? Accepts { get; set; } = true;

        public ManualResetEventSlim Slow { get; } = new(initialState: true);

        public ConcurrentQueue<string> Told { get; } = [];

        public async Task<bool> AcceptAsync(string name, long size, CancellationToken withdrawn)
        {
            Told.Enqueue($"ask {name}");
            if (Accepts is null)
            {
                await Task.Delay(Timeout.Infinite, withdrawn);
            }

            return Accepts == true;
        }

        public void Advanced(long bytes) => Slow.Wait(Patience);

        public void Saved(string name) => Told.Enqueue($"saved {name}");

        public void Stopped(FileProblem? problem) => Told.Enqueue($"stopped {problem}");
    }

    private sealed class Direct(Action<long> report) : IProgress<long>
    {
        public void Report(long value) => report(value);
    }

    /// <summary>Un archivo sin final, que se cancela solo al llegar a un punto.</summary>
    private sealed class SlowStream(CancellationTokenSource stop, long after) : Stream
    {
        private long _read;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            _read += buffer.Length;
            if (_read > after)
            {
                stop.Cancel();
            }

            return buffer.Length;
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
