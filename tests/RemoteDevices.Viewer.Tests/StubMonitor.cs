using RemoteDevices.Android.Devices;

namespace RemoteDevices.Viewer.Tests;

/// <summary>Permite a una prueba decidir qué móviles "hay".</summary>
internal sealed class StubMonitor : IDeviceMonitor
{
    public event EventHandler<DeviceSnapshot>? Changed;

    public int Retries { get; private set; }

    public void Show(MonitorStatus status, params AndroidDevice[] devices) =>
        Changed?.Invoke(this, new DeviceSnapshot(status, devices));

    public void Fail(string error) => Changed?.Invoke(this, new DeviceSnapshot(MonitorStatus.Failed, [], error));

    public void Start()
    {
    }

    public void RetryNow() => Retries++;

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
