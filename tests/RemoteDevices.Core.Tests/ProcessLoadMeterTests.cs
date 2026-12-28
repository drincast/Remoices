using System.Diagnostics;
using RemoteDevices.Core.Diagnostics;

namespace RemoteDevices.Core.Tests;

public sealed class ProcessLoadMeterTests
{
    [Fact]
    public void Sees_the_work_of_one_busy_thread()
    {
        var meter = new ProcessLoadMeter();
        var clock = Stopwatch.StartNew();
        while (clock.ElapsedMilliseconds < 200)
        {
            // ocupa un núcleo
        }

        ProcessLoad load = meter.Read();

        Assert.InRange(load.CpuPercent, 1, 101);
        Assert.InRange(load.MemoryMegabytes, 10, 4096);
    }
}
