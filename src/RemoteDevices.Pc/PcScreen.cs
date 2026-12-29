using System.Threading.Channels;
using RemoteDevices.Core.Media;
using RemoteDevices.Link;
using RemoteDevices.Link.Messages;
using RemoteDevices.Link.Messages.Screen;
using RemoteDevices.Link.Transport;

namespace RemoteDevices.Pc;

/// <summary>
/// La pantalla del otro PC, como una fuente de video más. Los avisos llegan en el hilo que lee la red.
/// </summary>
public sealed class PcScreen : IVideoSource
{
    private readonly LinkSession _link;
    private readonly Channel<(ScreenFrame Frame, ReadOnlyMemory<byte> Data)> _frames =
        Channel.CreateUnbounded<(ScreenFrame, ReadOnlyMemory<byte>)>(new UnboundedChannelOptions { SingleWriter = true });

    private long? _reading;

    internal PcScreen(LinkSession link)
    {
        _link = link;
        _ = link.Ended.ContinueWith(
            ended => _frames.Writer.TryComplete(ended.Result), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
    }

    /// <summary>Llegó la lista de pantallas, o cambió.</summary>
    public event Action<IReadOnlyList<ScreenInfo>>? ScreensChanged;

    public event Action<ScreenState>? StateChanged;

    public event Action<CursorShape>? CursorChanged;

    public event Action<CursorPosition>? CursorMoved;

    public VideoCodec Codec => VideoCodec.H264;

    /// <summary>Imágenes que llegaron y nadie ha pedido.</summary>
    internal int Waiting => _frames.Reader.Count;

    /// <summary>La que se pidió, o vacío si todavía ninguna.</summary>
    internal string Current { get; private set; } = "";

    /// <summary>Pide ver una pantalla, o cambia la que se ve.</summary>
    public void Show(StartScreen request)
    {
        ArgumentNullException.ThrowIfNull(request);
        Current = request.ScreenId;
        _link.Post(MessageType.ScreenStart, request.Write());
    }

    public void Stop() => _link.Post(MessageType.ScreenStop, default);

    /// <exception cref="LinkException">Terminó la conexión.</exception>
    public async ValueTask<VideoPacket?> ReadAsync(CancellationToken cancellation = default)
    {
        // Pedir otra imagen quiere decir que la anterior ya se decodificó. El otro PC espera ese aviso para seguir.
        if (_reading is { } shown)
        {
            _reading = null;
            _link.Post(MessageType.ScreenFrameShown, new ScreenFrameShown(shown).Write());
        }

        (ScreenFrame frame, ReadOnlyMemory<byte> data) = await ReadNextAsync(cancellation).ConfigureAwait(false);
        _reading = frame.Time;
        TimeSpan here = new TimeSpan(frame.Time) - _link.ClockOffset;
        return new VideoPacket(data, here, frame.IsKeyFrame) { Size = (frame.Width, frame.Height) };
    }

    public ValueTask DisposeAsync()
    {
        Stop();
        return ValueTask.CompletedTask;
    }

    internal bool Handle(Message message)
    {
        switch (message.Type)
        {
            case MessageType.ScreenList:
                ScreensChanged?.Invoke(ScreenList.Read(message).Screens);
                return true;
            case MessageType.ScreenState:
                StateChanged?.Invoke(ScreenStateChanged.Read(message).State);
                return true;
            case MessageType.ScreenFrame:
                var frame = ScreenFrame.Read(message, out ReadOnlyMemory<byte> data);
                _frames.Writer.TryWrite((frame, data));
                return true;
            case MessageType.CursorShape:
                CursorChanged?.Invoke(CursorShape.Read(message));
                return true;
            case MessageType.CursorPosition:
                CursorMoved?.Invoke(CursorPosition.Read(message));
                return true;
            default:
                return false;
        }
    }

    private async ValueTask<(ScreenFrame Frame, ReadOnlyMemory<byte> Data)> ReadNextAsync(CancellationToken cancellation)
    {
        try
        {
            return await _frames.Reader.ReadAsync(cancellation).ConfigureAwait(false);
        }
        catch (ChannelClosedException error) when (error.InnerException is LinkException reason)
        {
            throw reason;
        }
    }
}
