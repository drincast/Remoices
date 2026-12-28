using RemoteDevices.Android.Screen;
using RemoteDevices.Simulation;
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
