using System.Diagnostics;
using Microsoft.Extensions.Logging;
using RemoteDevices.Core.Diagnostics;
using RemoteDevices.Link;
using RemoteDevices.Link.Messages;
using RemoteDevices.Link.Messages.Screen;
using RemoteDevices.Link.Transport;
using RemoteDevices.ScreenEncoding;

namespace RemoteDevices.Agent.Core.Screen;

/// <summary>
/// Manda la pantalla al visor mientras la pida. Si no cambia nada, no comprime ni envía nada.
/// </summary>
public sealed class ScreenFeature : IAgentFeature
{
    private static readonly TimeSpan CursorEvery = TimeSpan.FromMilliseconds(16);
    private static readonly TimeSpan RetryEvery = TimeSpan.FromMilliseconds(500);

    // Lo que espera una captura antes de mirar si hay algo más que hacer.
    private static readonly TimeSpan LongestWait = TimeSpan.FromMilliseconds(250);

    private readonly LinkSession _session;
    private readonly IScreenSource _source;
    private readonly ILogger _log;
    private readonly FlowControl _flow = new(TimeProvider.System);
    private readonly Lock _gate = new();
    private readonly Thread _thread;
    private readonly AutoResetEvent _changed = new(false);
    private IReadOnlyList<ScreenInfo> _announced;
    private CancellationTokenSource _current = new();
    private StartScreen? _request;
    private ScreenState? _state;
    private volatile bool _stopped;

    public ScreenFeature(LinkSession session, IScreenSource source, ILogger log)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(source);
        (_session, _source, _log) = (session, source, log);
        _announced = source.List();
        session.Post(MessageType.ScreenList, new ScreenList(_announced).Write());
        _thread = new Thread(Run) { IsBackground = true, Name = "Agent screen" };
        _thread.Start();
    }

    public bool Handle(Message message)
    {
        switch (message.Type)
        {
            case MessageType.ScreenStart:
                Request(StartScreen.Read(message));
                return true;
            case MessageType.ScreenStop:
                Request(null);
                return true;
            case MessageType.ScreenFrameShown:
                return _flow.Shown(ScreenFrameShown.Read(message).Time)
                    ? true
                    : throw new LinkException(LinkProblem.Protocol, "El visor dice que mostró una imagen que no se le mandó.");
            default:
                return false;
        }
    }

    public void Dispose()
    {
        _stopped = true;
        Request(null);
        _thread.Join();
        _current.Dispose();
        _changed.Dispose();
        _flow.Dispose();
    }

    private void Request(StartScreen? request)
    {
        lock (_gate)
        {
            _request = request;
            _current.Cancel();
        }

        _changed.Set();
        _flow.Wake();
    }

    private void Run()
    {
        while (!_stopped)
        {
            StartScreen? request;
            CancellationToken changed;
            lock (_gate)
            {
                request = _request;
                if (_current.IsCancellationRequested)
                {
                    _current.Dispose();
                    _current = new CancellationTokenSource();
                    _state = null;
                }

                changed = _current.Token;
            }

            if (request is null)
            {
                _changed.WaitOne();
                continue;
            }

            try
            {
                Show(request, changed);
            }
            catch (OperationCanceledException)
            {
                // Se pidió otra cosa mientras se abría.
            }
            catch (LinkException)
            {
                // Terminó la conexión; la sesión ya lo sabe y desecha esto.
                _changed.WaitOne(RetryEvery);
            }
            catch (ScreenUnavailableException error)
            {
                if (error.State != ScreenState.Showing)
                {
                    Report(error.State, error);
                    Pause(error.State, changed);
                }

                AnnounceScreens();
            }
            catch (Exception error)
            {
                // Una pantalla que falla no puede dejar al agente sin atender el resto.
                Report(ScreenState.Failed, error);
                Pause(ScreenState.Failed, changed);
            }
        }
    }

    /// <summary>Un no de la persona dura hasta que el visor lo vuelva a pedir; lo demás se reintenta solo.</summary>
    private static void Pause(ScreenState state, CancellationToken changed) =>
        changed.WaitHandle.WaitOne(state == ScreenState.Denied ? Timeout.InfiniteTimeSpan : RetryEvery);

    private void Show(StartScreen request, CancellationToken changed)
    {
        using IScreenCapture capture = _source.Open(request.ScreenId, state => Report(state, null), changed);

        // Con Wayland no se sabe qué pantallas hay hasta que la persona da permiso.
        AnnounceScreens();
        bool half = request.HalfSize || !ScreenEncoder.Fits(capture.Width, capture.Height);
        int divide = half ? 2 : 1;
        using var picture = new I420Buffer((capture.Width / divide) & ~1, (capture.Height / divide) & ~1);
        using var encoder = new ScreenEncoder(picture.Width, picture.Height, _flow.Qp, EncoderThreads());
        using var cursor = new CursorSender(_session, capture.Cursor, CursorEvery);
        TimeSpan frameTime = TimeSpan.FromSeconds(1) / request.FramesPerSecond;
        long last = 0;
        bool pending = false;
        int sentQp = 0;
        while (!changed.IsCancellationRequested)
        {
            // Se espera antes de capturar, no después: así lo que se manda es siempre lo más nuevo.
            if (!_flow.Wait(LongestWait))
            {
                continue;
            }

            TimeSpan early = frameTime - Stopwatch.GetElapsedTime(last);
            if (last != 0 && early > TimeSpan.Zero)
            {
                Thread.Sleep(early);
            }

            TimeSpan time = PcClock.Now;
            if (capture.TryCapture(pending ? TimeSpan.Zero : LongestWait, out ScreenPixels pixels))
            {
                time = PcClock.Now;
                Convert(pixels, picture, half);
                capture.Release();
                pending = true;
            }
            else if (!pending && sentQp > FlowControl.BestQp)
            {
                // Lo último salió con peor calidad para no llegar tarde, y ya no hay prisa.
                _flow.Settle();
                pending = true;
            }

            if (!pending)
            {
                continue;
            }

            last = Stopwatch.GetTimestamp();
            pending = false;
            sentQp = _flow.Qp;
            encoder.SetQp(sentQp);
            EncodedPicture encoded = encoder.Encode(picture, keyFrame: false);
            if (encoded.Data.IsEmpty)
            {
                continue;
            }

            Report(ScreenState.Showing, null);
            _flow.Sent(time.Ticks);
            _session.SendAsync(
                MessageType.ScreenFrame,
                new ScreenFrame(encoded.IsKeyFrame, picture.Width, picture.Height, time.Ticks).WriteHeader(),
                encoded.Data,
                SendPriority.Screen).GetAwaiter().GetResult();
        }
    }

    private static unsafe void Convert(ScreenPixels pixels, I420Buffer picture, bool half) =>
        BgraToI420.Convert((byte*)pixels.Address, pixels.Stride, picture, half);

    // La mitad de los procesadores, y no más de cuatro: el PC es de otra persona y lo está usando.
    private static int EncoderThreads() => Math.Clamp(Environment.ProcessorCount / 2, 1, 4);

    private void Report(ScreenState state, Exception? error)
    {
        if (_state != state)
        {
            _state = state;
            _session.Post(MessageType.ScreenState, new ScreenStateChanged(state).Write());
            _log.LogInformation(error, "Pantalla: {State}", state);
        }
    }

    private void AnnounceScreens()
    {
        IReadOnlyList<ScreenInfo> screens = _source.List();
        if (!screens.SequenceEqual(_announced))
        {
            _announced = screens;
            _session.Post(MessageType.ScreenList, new ScreenList(screens).Write());
        }
    }
}
