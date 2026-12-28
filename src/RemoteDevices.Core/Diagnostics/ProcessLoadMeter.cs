using System.Diagnostics;

namespace RemoteDevices.Core.Diagnostics;

/// <param name="CpuPercent">Parte de todo el procesador del PC, sumando sus núcleos. 100 es el PC entero.</param>
/// <param name="MemoryMegabytes">Memoria física que ocupa la app.</param>
public readonly record struct ProcessLoad(double CpuPercent, double MemoryMegabytes);

/// <summary>Mide lo que consume esta app entre una lectura y la siguiente.</summary>
public sealed class ProcessLoadMeter
{
    private TimeSpan _lastTime = PcClock.Now;
    private TimeSpan _lastCpu = Environment.CpuUsage.TotalTime;

    public ProcessLoad Read()
    {
        TimeSpan time = PcClock.Now;
        TimeSpan cpu = Environment.CpuUsage.TotalTime;
        TimeSpan elapsed = time - _lastTime;
        double percent = elapsed > TimeSpan.Zero ? (cpu - _lastCpu) / elapsed / Environment.ProcessorCount * 100 : 0;
        (_lastTime, _lastCpu) = (time, cpu);
        return new ProcessLoad(percent, Environment.WorkingSet / 1048576.0);
    }
}
