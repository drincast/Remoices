using Microsoft.Extensions.Logging.Abstractions;
using Remoices.Android.Diagnostics;
using Remoices.Android.Screen;
using Remoices.Scrcpy;
using Remoices.Scrcpy.Control;
using Remoices.Simulation;
using Remoices.Video;
using Remoices.Video.Recorder;
using Remoices.Video.Sound;
using Remoices.Viewer.Services;
using Remoices.Viewer.Toolkit;
using Remoices.Viewer.ViewModels;

namespace Remoices.Viewer.Tests;

internal sealed class StubScreenshots : IScreenshotService
{
    public byte[] Png { get; set; } = TestPattern.Png(40, 80);

    public Exception? Error { get; set; }

    public TaskCompletionSource? Gate { get; set; }

    public async Task<byte[]> CaptureAsync(string serial, CancellationToken cancellation = default)
    {
        if (Gate is not null)
        {
            await Gate.Task;
        }

        return Error is null ? Png : throw Error;
    }
}

internal sealed class StubSaver : IImageSaver
{
    public string? Path { get; set; } = "imagen.png";

    public string? Name { get; private set; }

    public byte[]? Saved { get; private set; }

    public Task<string?> SaveAsync(string suggestedName, byte[] png)
    {
        (Name, Saved) = (suggestedName, png);
        return Task.FromResult(Path);
    }
}

internal sealed class StubLiveScreen : ILiveScreen
{
    private int _running;

    public List<string> Started { get; } = [];

    /// <summary>Lo que hace el móvil. Si no se indica, envía video hasta que lo apaguen.</summary>
    public Func<Task<string?>>? Script { get; set; }

    /// <summary>Lo que tarda en quedar limpio el móvil después de apagarlo.</summary>
    public TimeSpan Cleanup { get; set; }

    /// <summary>Verdadero si alguna vez hubo dos videos a la vez.</summary>
    public bool Overlapped { get; private set; }

    /// <summary>Opciones de cada video que se pidió.</summary>
    public List<ScrcpyOptions> Options { get; } = [];

    /// <summary>Modelo listo para una prueba que no mira la calidad ni las mediciones.</summary>
    public static LiveViewModel ViewModel(ILiveScreen screen, ISettingsStore<VideoQuality>? store = null, IDeviceProbe? probe = null,
        StubClipboard? clipboard = null, ISettingsStore<Preferences>? preferences = null, RecordingViewModel? recording = null,
        IUiToolkit? toolkit = null) =>
        new(toolkit ?? new AvaloniaToolkit(), screen, new QualityViewModel(store ?? new StubStore<VideoQuality>(new VideoQuality())),
            new PreferencesViewModel(preferences ?? new StubStore<Preferences>(new Preferences())), clipboard ?? new StubClipboard(),
            recording ?? new RecordingViewModel(new SessionRecorder(), new StubVideoFolder(), TimeProvider.System),
            new LiveStatsViewModel(probe ?? new StubProbe(), NullLogger.Instance, TimeSpan.FromMilliseconds(20)));

    /// <summary>Lo que recibió la app para mostrar cada video.</summary>
    public List<LiveTarget> Targets { get; } = [];

    public async Task<string?> PlayAsync(string serial, ScrcpyOptions options, LiveTarget target, CancellationToken cancellation)
    {
        Targets.Add(target);
        Started.Add(serial);
        Options.Add(options);
        Overlapped |= Interlocked.Increment(ref _running) > 1;
        try
        {
            if (Script is not null)
            {
                return await Script();
            }

            await Task.Delay(Timeout.Infinite, cancellation);
            return null;
        }
        finally
        {
            await Task.Delay(Cleanup, CancellationToken.None);
            Interlocked.Decrement(ref _running);
        }
    }
}

internal sealed class StubPhone : IPhoneControl
{
    public List<(TouchAction Action, int Finger, ScreenPoint Point)> Touches { get; } = [];

    public List<(ScreenPoint Point, double Right, double Up)> Scrolls { get; } = [];

    public List<(PhoneKey Key, PhoneModifiers Modifiers)> Keys { get; } = [];

    public List<string> Texts { get; } = [];

    public void Press(PhoneKey key, PhoneModifiers modifiers = PhoneModifiers.None) => Keys.Add((key, modifiers));

    public List<string?> Pasted { get; } = [];

    public void Paste(Task<string?> text) => Pasted.Add(text.Result);

    public void Type(string text) => Texts.Add(text);

    public void Touch(TouchAction action, int finger, ScreenPoint point) => Touches.Add((action, finger, point));

    public int Refreshes { get; private set; }

    public void Refresh() => Refreshes++;

    public void Scroll(ScreenPoint point, double right, double up) => Scrolls.Add((point, right, up));
}

/// <summary>Una carpeta vacía, que se borra al terminar la prueba.</summary>
internal sealed class StubVideoFolder : IVideoFolder, IDisposable
{
    public string Path { get; set; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "videos-" + Guid.NewGuid().ToString("N"));

    public int Opened { get; private set; }

    public Task OpenAsync()
    {
        Opened++;
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        if (Directory.Exists(Path))
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}

internal sealed class StubSpeaker : ISoundOutput
{
    private int _samples;

    public int Samples => _samples;

    public bool IsClosed { get; private set; }

    public void Play(ReadOnlySpan<float> samples, TimeSpan time) => Interlocked.Add(ref _samples, samples.Length);

    public void Dispose() => IsClosed = true;
}

internal sealed class StubStore<T>(T settings) : ISettingsStore<T>
{
    public T Settings { get; private set; } = settings;

    public int Saves { get; private set; }

    public T Load() => Settings;

    public void Save(T settings) => (Settings, Saves) = (settings, Saves + 1);
}

internal sealed class StubClipboard : IPcClipboard
{
    public string? Text { get; set; }

    public int Writes { get; private set; }

    public Task<string?> ReadAsync() => Task.FromResult(Text);

    public Task WriteAsync(string text)
    {
        (Text, Writes) = (text, Writes + 1);
        return Task.CompletedTask;
    }
}

/// <summary>Móvil que trabaja a la mitad y cuyo reloj va igual que el de este PC.</summary>
internal sealed class StubProbe : IDeviceProbe
{
    private long _checks;

    public Exception? Error { get; init; }

    public Task<ClockOffset?> ReadClockAsync(string serial, CancellationToken cancellation = default) => Error is null
        ? Task.FromResult<ClockOffset?>(new ClockOffset(TimeSpan.FromMilliseconds(-2), TimeSpan.FromMilliseconds(2)))
        : Task.FromException<ClockOffset?>(Error);

    public Task<DeviceCounters?> ReadCountersAsync(string serial, CancellationToken cancellation = default) =>
        Task.FromResult<DeviceCounters?>(new DeviceCounters(++_checks * 50, _checks * 100, 31.5));
}
