using RemoteDevices.Adb.Setup;

namespace RemoteDevices.Viewer.Tests;

internal sealed class StubInstaller : IAdbInstaller
{
    public bool IsSupported { get; init; } = true;

    public Exception? Error { get; init; }

    public int Calls { get; private set; }

    public Task InstallAsync(CancellationToken cancellation = default)
    {
        Calls++;
        return Error is null ? Task.CompletedTask : Task.FromException(Error);
    }
}
