using System.Net.Sockets;
using Microsoft.Extensions.Logging;
using RemoteDevices.Adb;
using RemoteDevices.Adb.Setup;

namespace RemoteDevices.Android.Devices;

public enum MonitorStatus
{
    Starting,
    Running,
    AdbNotFound,
    Failed,
}

public sealed record DeviceSnapshot(MonitorStatus Status, IReadOnlyList<AndroidDevice> Devices, string? Error = null);

public interface IDeviceMonitor : IAsyncDisposable
{
    /// <summary>Avisa de cada cambio, desde un hilo en segundo plano.</summary>
    event EventHandler<DeviceSnapshot>? Changed;

    void Start();

    /// <summary>Reintenta ya, sin esperar la pausa. Se usa al terminar de instalar adb.</summary>
    void RetryNow();
}

/// <summary>
/// Sigue los móviles conectados. adb avisa de cada cambio, así que no hay consultas repetidas.
/// Si adb falla o se cierra, lo reintenta solo.
/// </summary>
public sealed class DeviceMonitor(IAdbClient adb, IAdbServerStarter starter, ILogger logger, TimeSpan? retryDelay = null)
    : IDeviceMonitor
{
    private readonly DevicePropertiesReader _reader = new(adb);
    private readonly TimeSpan _retryDelay = retryDelay ?? TimeSpan.FromSeconds(3);
    private readonly CancellationTokenSource _stop = new();
    private readonly SemaphoreSlim _retry = new(0);
    private Dictionary<string, AndroidDevice> _known = [];
    private Task _loop = Task.CompletedTask;

    public event EventHandler<DeviceSnapshot>? Changed;

    public void Start()
    {
        if (_loop.IsCompleted)
        {
            _loop = Task.Run(() => RunAsync(_stop.Token));
        }
    }

    public void RetryNow() => _retry.Release();

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        await _loop.ConfigureAwait(false);
        _stop.Dispose();
        _retry.Dispose();
    }

    private async Task RunAsync(CancellationToken cancellation)
    {
        Publish(new DeviceSnapshot(MonitorStatus.Starting, []));
        while (!cancellation.IsCancellationRequested)
        {
            try
            {
                await starter.EnsureStartedAsync(cancellation).ConfigureAwait(false);
                await FollowAsync(cancellation).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                return;
            }
            catch (AdbNotFoundException)
            {
                Publish(new DeviceSnapshot(MonitorStatus.AdbNotFound, []));
            }
            catch (Exception error) when (error is AdbException or IOException or SocketException)
            {
                logger.LogWarning(error, "Se perdió la conexión con adb; se reintenta");
                Publish(new DeviceSnapshot(MonitorStatus.Failed, [], error.Message));
            }

            _known = [];
            try
            {
                await _retry.WaitAsync(_retryDelay, cancellation).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private async Task FollowAsync(CancellationToken cancellation)
    {
        await foreach (IReadOnlyList<AdbDevice> list in adb.TrackDevicesAsync(cancellation).ConfigureAwait(false))
        {
            AndroidDevice[] devices = await Task.WhenAll(list.Select(d => DescribeAsync(d, cancellation))).ConfigureAwait(false);

            // Algunos móviles baratos comparten el número de serie.
            _known = devices.Where(d => d.ApiLevel is not null).DistinctBy(d => d.Serial).ToDictionary(d => d.Serial);
            Publish(new DeviceSnapshot(MonitorStatus.Running, devices));
        }
    }

    private async Task<AndroidDevice> DescribeAsync(AdbDevice device, CancellationToken cancellation)
    {
        var basic = new AndroidDevice(device.Serial, device.State) { Model = device.Model };
        if (device.State != AdbDeviceState.Online)
        {
            return basic;
        }

        if (_known.TryGetValue(device.Serial, out AndroidDevice? known))
        {
            return known;
        }

        try
        {
            return await _reader.ReadAsync(device, cancellation).ConfigureAwait(false);
        }
        catch (Exception error) when (error is AdbException or IOException or SocketException)
        {
            // Se pudo desconectar justo ahora; adb avisará con otra lista.
            logger.LogWarning(error, "No se pudieron leer los datos de un móvil");
            return basic;
        }
    }

    private void Publish(DeviceSnapshot snapshot) => Changed?.Invoke(this, snapshot);
}
