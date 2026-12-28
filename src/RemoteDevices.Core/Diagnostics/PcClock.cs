using System.Diagnostics;

namespace RemoteDevices.Core.Diagnostics;

/// <summary>Reloj de este PC para medir retrasos: avanza parejo y no cambia si se ajusta la hora.</summary>
public static class PcClock
{
    public static TimeSpan Now => Stopwatch.GetElapsedTime(0);
}
