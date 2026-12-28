using RemoteDevices.Android.Screen;
using RemoteDevices.Simulation;
using RemoteDevices.Video;
using RemoteDevices.Viewer.Services;

namespace RemoteDevices.Viewer.Tests;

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

    public async Task<string?> PlayAsync(string serial, IPictureSink sink, CancellationToken cancellation)
    {
        Started.Add(serial);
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
