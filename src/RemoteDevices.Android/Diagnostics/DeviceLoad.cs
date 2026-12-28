using System.Globalization;

namespace RemoteDevices.Android.Diagnostics;

/// <summary>Contadores del procesador del móvil desde que encendió, y temperatura de su batería.</summary>
public readonly record struct DeviceCounters(long Busy, long Total, double? Temperature)
{
    /// <summary>Lee la salida de "cat /proc/stat; dumpsys battery". Devuelve null si el móvil no la permite.</summary>
    internal static DeviceCounters? Parse(string text)
    {
        long[]? times = null;
        double? temperature = null;
        foreach (string line in text.Split('\n'))
        {
            string[] words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (words is ["cpu", .. string[] values] && values.Length >= 8)
            {
                // Los ocho primeros no se pisan entre sí; los siguientes ya están contados en ellos.
                times = [.. values.Take(8).Select(v => long.TryParse(v, CultureInfo.InvariantCulture, out long n) ? n : 0)];
            }
            else if (words is ["temperature:", string tenths]
                && int.TryParse(tenths, CultureInfo.InvariantCulture, out int value))
            {
                temperature = value / 10.0;
            }
        }

        if (times is null)
        {
            return null;
        }

        long total = times.Sum();
        long idle = times[3] + times[4]; // sin trabajo, y esperando al almacenamiento
        return new DeviceCounters(total - idle, total, temperature);
    }

    /// <summary>Uso de todo el procesador del móvil, por cualquier app, desde otra lectura. 100 son todos los núcleos.</summary>
    public double? CpuPercentSince(DeviceCounters earlier) =>
        Total > earlier.Total ? Math.Clamp(100.0 * (Busy - earlier.Busy) / (Total - earlier.Total), 0, 100) : null;
}
