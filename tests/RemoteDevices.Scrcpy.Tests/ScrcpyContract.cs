using Microsoft.Extensions.Logging.Abstractions;
using RemoteDevices.Adb;
using RemoteDevices.Core.Media;
using RemoteDevices.Scrcpy.Control;
using RemoteDevices.Simulation;

namespace RemoteDevices.Scrcpy.Tests;

/// <summary>
/// Ciclo de vida del video. Corre contra el servidor adb simulado y contra el adb real; en los dos casos
/// el móvil y su programa de scrcpy son simulados.
/// </summary>
public abstract class ScrcpyContract : IDisposable
{
    private readonly string _serverFile = Path.GetTempFileName();

    protected ScrcpyContract()
    {
        File.WriteAllText(_serverFile, "programa");
        Phone.Video.StartDelay = TimeSpan.FromMilliseconds(250);
        Phone.Video.FrameInterval = TimeSpan.FromMilliseconds(2);
    }

    protected static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    protected FakePhone Phone { get; } = new("SIMULADO01");

    protected abstract AdbClient Adb { get; }

    protected abstract string Serial { get; }

    public void Dispose()
    {
        File.Delete(_serverFile);
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task Receives_the_screen_of_the_phone()
    {
        await using ScrcpySession session = await StartAsync();

        Assert.Equal(VideoCodec.H264, session.Codec);
        Assert.Equal(Phone.Model, session.DeviceName);
        VideoPacket first = (await session.ReadAsync(Cancellation))!.Value;
        Assert.True(first.IsKeyFrame);
        Assert.Equal([.. Recording.Portrait.Config, .. Recording.Portrait.Frames[0].Data], first.Data.ToArray());
        TimeSpan previous = first.Time;
        for (int i = 1; i < 60; i++)
        {
            VideoPacket packet = (await session.ReadAsync(Cancellation))!.Value;
            Assert.Equal(Recording.Portrait.Frames[i].Data, packet.Data.ToArray());
            Assert.True(packet.Time > previous);
            previous = packet.Time;
        }
    }

    [Fact]
    public async Task Asks_for_the_requested_quality()
    {
        var options = new ScrcpyOptions { MaxSize = 1280, MaxFps = 30, BitRate = 4_000_000 };
        await using ScrcpySession session = await StartAsync(options);

        string command = Phone.Commands.Last();
        Assert.EndsWith("video_codec=h264 max_size=1280 max_fps=30 video_bit_rate=4000000", command, StringComparison.Ordinal);
        Assert.Contains("control=true audio=false", command, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Receives_the_sound_with_the_clock_of_the_video()
    {
        await using ScrcpySession session = await StartAsync(new ScrcpyOptions { Sound = true });

        Assert.Contains("audio=true audio_codec=aac audio_bit_rate=128000", Phone.Commands.Last(), StringComparison.Ordinal);
        AudioPacket config = (await session.Audio!.ReadAsync(Cancellation))!.Value;
        Assert.True(config.IsConfig);
        Assert.Equal(RecordedSound.Tone.Config, config.Data.ToArray());
        TimeSpan start = (await session.ReadAsync(Cancellation))!.Value.Time;
        for (int i = 0; i < 10; i++)
        {
            AudioPacket packet = (await session.Audio.ReadAsync(Cancellation))!.Value;
            Assert.False(packet.IsConfig);
            Assert.Equal(RecordedSound.Tone.Packets[i], packet.Data.ToArray());
            Assert.InRange((packet.Time - start - (i * RecordedSound.PacketDuration)).TotalMilliseconds, -500, 500);
        }

        Assert.NotNull(await session.ReadAsync(Cancellation));
    }

    [Fact]
    public async Task Goes_on_without_sound_when_the_phone_cannot_capture_it()
    {
        Phone.Video.Sound = null;
        await using ScrcpySession session = await StartAsync(new ScrcpyOptions { Sound = true });

        Assert.Null(await session.Audio!.ReadAsync(Cancellation));
        Assert.True(session.Audio.IsRejected);
        Assert.Null(await session.Audio.ReadAsync(Cancellation));
        Assert.True((await session.ReadAsync(Cancellation))!.Value.IsKeyFrame);
    }

    [Fact]
    public async Task Sends_a_complete_picture_when_it_is_asked_to()
    {
        await using ScrcpySession session = await StartAsync();
        byte[] first = (await session.ReadAsync(Cancellation))!.Value.Data.ToArray();
        Assert.False((await session.ReadAsync(Cancellation))!.Value.IsKeyFrame);

        session.Control.Refresh();

        // La grabación simulada solo trae la configuración al empezar de nuevo.
        VideoPacket packet = default;
        while (!packet.IsKeyFrame || packet.Data.Length != first.Length)
        {
            packet = (await session.ReadAsync(Cancellation))!.Value;
        }

        Assert.Equal(first, packet.Data.ToArray());
        Assert.Equal((540, 1200), packet.Size);
    }

    [Fact]
    public async Task Touches_drags_and_scrolls()
    {
        await using ScrcpySession session = await StartAsync();
        var start = new ScreenPoint(10, 1199, 540, 1200);
        ScreenPoint end = start with { X = 300, Y = 20 };

        session.Control.Touch(TouchAction.Down, 0, start);
        session.Control.Touch(TouchAction.Move, 0, end);
        session.Control.Touch(TouchAction.Up, 0, end);
        session.Control.Touch(TouchAction.Down, 3, start);
        session.Control.Scroll(end, 0.5, -2);
        await ReadUntilAsync(session, () => Phone.Video.Input.Orders.Count == 5);

        Assert.Equal(
            [
                new TouchOrder(0, -2, 10, 1199, 540, 1200, 1),
                new TouchOrder(2, -2, 300, 20, 540, 1200, 1),
                new TouchOrder(1, -2, 300, 20, 540, 1200, 0),
                new TouchOrder(0, 3, 10, 1199, 540, 1200, 1),
                new ScrollOrder(300, 20, 540, 1200, 0.5, -2),
            ],
            Phone.Video.Input.Orders);
    }

    [Fact]
    public async Task Sends_only_the_last_position_when_the_mouse_moves_faster_than_the_connection()
    {
        const int Moves = 20_000;
        await using ScrcpySession session = await StartAsync();

        session.Control.Touch(TouchAction.Down, 0, new ScreenPoint(0, 0, 540, 1200));
        for (int i = 1; i <= Moves; i++)
        {
            session.Control.Touch(TouchAction.Move, 0, new ScreenPoint(i % 540, i % 1200, 540, 1200));
        }

        session.Control.Touch(TouchAction.Up, 0, new ScreenPoint(1, 1, 540, 1200));
        await ReadUntilAsync(session, () => Phone.Video.Input.Orders.Count > 0 && Phone.Video.Input.Orders[^1] is TouchOrder { Action: 1 });

        IReadOnlyList<PhoneOrder> orders = Phone.Video.Input.Orders;
        Assert.InRange(orders.Count, 3, Moves);
        Assert.Equal(new TouchOrder(2, -2, Moves % 540, Moves % 1200, 540, 1200, 1), orders[^2]);
    }

    [Fact]
    public async Task Types_accents_as_keys_without_touching_the_clipboard()
    {
        await using ScrcpySession session = await StartAsync();

        foreach (char letter in "El niño comió pingüino. ÁÉÍÓÚÜÑ")
        {
            session.Control.Type(letter.ToString());
        }

        session.Control.Type("e\u0301"); // la e y su tilde por separado, como las manda algún teclado
        await ReadUntilAsync(session, () => Phone.Video.Input.Field.Text.Length == 32);

        Assert.Equal("El niño comió pingüino. ÁÉÍÓÚÜÑé", Phone.Video.Input.Field.Text);
        Assert.Empty(Phone.Video.Input.Clipboard);
    }

    [Fact]
    public async Task Pastes_what_has_no_key_in_android_and_keeps_the_order()
    {
        await using ScrcpySession session = await StartAsync();

        foreach (string text in (string[])["¿", "Q", "u", "é", "?", " ", "5", "€", " ", "👍🏽"])
        {
            session.Control.Type(text);
        }

        await ReadUntilAsync(session, () => Phone.Video.Input.Clipboard == "👍🏽");

        Assert.Equal("¿Qué? 5€ 👍🏽", Phone.Video.Input.Field.Text);
    }

    [Fact]
    public async Task Presses_keys_and_buttons()
    {
        await using ScrcpySession session = await StartAsync();

        session.Control.Press(PhoneKey.Back);
        session.Control.Press(PhoneKey.Recents);
        session.Control.Press(PhoneKey.Left, PhoneModifiers.Shift | PhoneModifiers.Ctrl);
        session.Control.Type("\r\u0003"); // no se escriben
        session.Control.Press(PhoneKey.A, PhoneModifiers.Ctrl);
        await ReadUntilAsync(session, () => Phone.Video.Input.Orders.Count == 8);

        Assert.Equal(
            [
                new BackOrder(0), new BackOrder(1),
                new KeyOrder(0, 187, 0), new KeyOrder(1, 187, 0),
                new KeyOrder(0, 21, 0x1001), new KeyOrder(1, 21, 0x1001),
                new KeyOrder(0, 29, 0x1000), new KeyOrder(1, 29, 0x1000),
            ],
            Phone.Video.Input.Orders);
    }

    [Fact]
    public async Task Tells_what_is_copied_on_the_phone()
    {
        await using ScrcpySession session = await StartAsync(new ScrcpyOptions { ShareClipboard = true });
        var copied = new List<string>();
        session.Copied = copied.Add;
        string huge = new('ñ', 100_000);

        Phone.Video.Input.Copy("Clave: ¡ñandú! 👍");
        Phone.Video.Input.Copy(huge);
        session.Control.Paste(Task.FromResult<string?>("del PC")); // esto no vuelve como un eco
        Phone.Video.Input.Copy("");
        await ReadUntilAsync(session, () => copied.Count == 3);

        Assert.Equal(["Clave: ¡ñandú! 👍", huge, ""], copied);
    }

    [Fact]
    public async Task What_is_copied_on_the_phone_stays_there_when_not_shared()
    {
        await using ScrcpySession session = await StartAsync();
        var copied = new List<string>();
        session.Copied = copied.Add;

        Phone.Video.Input.Copy("secreto");
        session.Control.Press(PhoneKey.Home);
        await ReadUntilAsync(session, () => Phone.Video.Input.Orders.Count == 2);

        Assert.Empty(copied);
    }

    [Fact]
    public async Task Pastes_the_text_of_the_computer_before_what_comes_next()
    {
        await using ScrcpySession session = await StartAsync();
        var reading = new TaskCompletionSource<string?>();

        session.Control.Paste(reading.Task);
        session.Control.Type("b");
        session.Control.Paste(Task.FromResult<string?>(null)); // pega lo que ya tiene el móvil
        session.Control.Paste(Task.FromException<string?>(new InvalidOperationException()));
        session.Control.Type("c");
        await Task.Delay(50, Cancellation);
        Assert.Empty(Phone.Video.Input.Orders);
        reading.SetResult("a\nñ¿");
        await ReadUntilAsync(session, () => Phone.Video.Input.Field.Text.EndsWith('c'));

        Assert.Equal("a\nñ¿ba\nñ¿c", Phone.Video.Input.Field.Text);
    }

    [Fact]
    public async Task Says_when_the_phone_does_not_allow_to_be_controlled()
    {
        Phone.Video.BlocksInput = true;
        await using ScrcpySession session = await StartAsync();
        Assert.False(session.InputBlocked.IsCompleted);

        session.Control.Touch(TouchAction.Down, 0, new ScreenPoint(0, 0, 540, 1200));
        await session.InputBlocked.WaitAsync(TimeSpan.FromSeconds(10), Cancellation);

        Assert.NotNull(await session.ReadAsync(Cancellation)); // se sigue viendo
        Assert.Null(session.Problem);
    }

    [Fact]
    public async Task Ignores_orders_after_it_is_closed()
    {
        ScrcpySession session = await StartAsync();
        await session.DisposeAsync();

        session.Control.Touch(TouchAction.Down, 0, new ScreenPoint(0, 0, 540, 1200));

        Assert.Empty(Phone.Video.Input.Orders);
    }

    [Fact]
    public async Task Leaves_nothing_running_on_the_phone()
    {
        ScrcpySession session = await StartAsync();
        await session.ReadAsync(Cancellation);
        Assert.Equal(1, Phone.Video.Sessions);

        await session.DisposeAsync();

        Assert.Equal(0, Phone.Video.Sessions);
        Assert.Empty(Phone.Files);
    }

    [Fact]
    public async Task Ends_when_the_phone_stops_sending()
    {
        await using ScrcpySession session = await StartAsync();
        await session.ReadAsync(Cancellation);

        await Phone.Video.Crash.CancelAsync();

        while (await session.ReadAsync(Cancellation) is not null)
        {
        }
    }

    [Fact]
    public async Task Ends_when_the_cable_is_unplugged()
    {
        await using ScrcpySession session = await StartAsync();
        await session.ReadAsync(Cancellation);

        await UnplugAsync();

        while (await session.ReadAsync(Cancellation) is not null)
        {
        }
    }

    [Fact]
    public async Task Explains_why_the_video_could_not_start()
    {
        Phone.Video.EncoderError = "Could not create default video encoder for h264";

        ScrcpyException error = await Assert.ThrowsAsync<ScrcpyException>(() => StartAsync());

        Assert.Equal(Phone.Video.EncoderError, error.Message);
        Assert.Equal(0, Phone.Video.Sessions);
    }

    [Fact]
    public async Task Can_be_cancelled_while_it_starts()
    {
        Phone.Video.StartDelay = TimeSpan.FromSeconds(30);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        stop.CancelAfter(300);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => StartAsync(cancellation: stop.Token));
    }

    /// <summary>Sigue leyendo el video mientras espera, como hace la app.</summary>
    protected static async Task ReadUntilAsync(ScrcpySession session, Func<bool> done)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        limit.CancelAfter(TimeSpan.FromSeconds(10));
        while (!done())
        {
            Assert.NotNull(await session.ReadAsync(limit.Token));
        }
    }

    protected Task<ScrcpySession> StartAsync(ScrcpyOptions? options = null, CancellationToken? cancellation = null) =>
        new ScrcpyConnector(Adb, NullLogger.Instance, _serverFile)
            .StartAsync(Serial, options ?? new ScrcpyOptions(), cancellation ?? Cancellation);

    protected abstract Task UnplugAsync();
}
