using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using RemoteDevices.Adb;
using RemoteDevices.Core.Diagnostics;

namespace RemoteDevices.Android.Diagnostics;

public interface IDeviceProbe
{
    /// <summary>Compara el reloj del móvil con el de este PC. Null si el móvil no lo permite.</summary>
    Task<ClockOffset?> ReadClockAsync(string serial, CancellationToken cancellation = default);

    /// <summary>Lee cuánto ha trabajado el móvil. Null si el móvil no lo permite.</summary>
    Task<DeviceCounters?> ReadCountersAsync(string serial, CancellationToken cancellation = default);
}

/// <summary>Pregunta con órdenes que traen todos los Android. No instala nada.</summary>
public sealed partial class DeviceProbe(IAdbClient adb) : IDeviceProbe
{
    private const int ClockSamples = 5;

    public async Task<ClockOffset?> ReadClockAsync(string serial, CancellationToken cancellation = default)
    {
        ClockOffset? best = null;
        for (int i = 0; i < ClockSamples; i++)
        {
            if (await ReadClockOnceAsync(serial, cancellation).ConfigureAwait(false) is not { } sample)
            {
                break;
            }

            best = best?.Combine(sample) ?? sample;
        }

        return best;
    }

    public async Task<DeviceCounters?> ReadCountersAsync(string serial, CancellationToken cancellation = default) =>
        DeviceCounters.Parse(
            await adb.ExecuteTextAsync(serial, "cat /proc/stat; dumpsys battery", cancellation).ConfigureAwait(false));

    /// <summary>
    /// El video trae la hora de un reloj del móvil que se detiene cuando duerme. Ninguna orden lo muestra solo,
    /// pero el estado de energía escribe líneas como "mLastWakeTime=5000 (300 ms ago)": 5000 + 300 es la hora actual.
    /// </summary>
    private async Task<ClockOffset?> ReadClockOnceAsync(string serial, CancellationToken cancellation)
    {
        TimeSpan asked = PcClock.Now;
        Stream output = await adb.ExecuteAsync(serial, "dumpsys power", cancellation).ConfigureAwait(false);
        using var reader = new StreamReader(output, Encoding.UTF8);
        while (await reader.ReadLineAsync(cancellation).ConfigureAwait(false) is { } line)
        {
            Match match = PastEvent().Match(line);
            if (match.Success)
            {
                TimeSpan answered = PcClock.Now;
                long uptime = Number(match, 1) + Number(match, 2);
                return ClockOffset.From(asked, answered, TimeSpan.FromMilliseconds(uptime));
            }
        }

        return null;
    }

    private static long Number(Match match, int group) => long.Parse(match.Groups[group].ValueSpan, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"=(\d{1,15}) \((\d{1,15}) ms ago\)")]
    private static partial Regex PastEvent();
}
