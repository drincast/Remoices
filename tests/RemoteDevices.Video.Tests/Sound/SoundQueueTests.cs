using RemoteDevices.Video.Sound;

namespace RemoteDevices.Video.Tests.Sound;

public sealed class SoundQueueTests
{
    private static readonly TimeSpan _packet = TimeSpan.FromSeconds(1024 / 48_000.0);

    [Theory]
    [InlineData(1.0005)]
    [InlineData(0.9995)]
    [InlineData(1)]
    public void Compensates_a_phone_whose_clock_runs_differently(double phoneSpeed)
    {
        // Diez minutos. Sin compensar, el atraso cambiaría 300 ms.
        (double delay, int cuts) = Play(TimeSpan.FromMinutes(10), phoneSpeed, _ => 0);

        Assert.Equal(1, cuts); // solo el silencio del principio
        Assert.InRange(delay, 30, 100);
    }

    [Fact]
    public void Keeps_more_when_the_sound_arrives_unevenly()
    {
        var random = new Random(5);

        (_, int early) = Play(TimeSpan.FromMinutes(1), 1, _ => random.NextDouble() * 120);
        (double delay, int all) = Play(TimeSpan.FromMinutes(10), 1, _ => random.NextDouble() * 120);

        Assert.InRange(all - early, -3, 3); // después de adaptarse ya no se corta
        Assert.InRange(delay, 60, 260);
    }

    [Fact]
    public void Does_not_take_a_silence_for_a_late_packet()
    {
        var queue = new SoundQueue();
        for (int i = 0; i < 50; i++)
        {
            queue.Next(TimeSpan.Zero, TimeSpan.FromSeconds(i * 5));
        }

        Assert.Equal(SoundQueue.MinReserve, queue.Reserve);
    }

    [Fact]
    public void Drops_what_is_too_late()
    {
        var queue = new SoundQueue();
        queue.Next(TimeSpan.Zero, TimeSpan.Zero);

        SoundStep step = queue.Next(TimeSpan.FromSeconds(1), _packet);

        Assert.True(step.Discard);
        Assert.Equal(SoundQueue.MinReserve, step.Silence);
    }

    /// <summary>Un altavoz y una conexión simulados. Devuelve lo que quedó guardado, en ms, y las veces que hubo un corte.</summary>
    private static (double Delay, int Cuts) Play(TimeSpan length, double phoneSpeed, Func<int, double> lateness)
    {
        var queue = new SoundQueue();
        double queued = 0;
        double speed = 1;
        double now = 0;
        int cuts = 0;
        for (int i = 0; i * _packet < length; i++)
        {
            double arrival = Math.Max(now, (i * _packet.TotalMilliseconds / phoneSpeed) + lateness(i));
            queued = Math.Max(0, queued - ((arrival - now) * speed));
            now = arrival;
            SoundStep step = queue.Next(TimeSpan.FromMilliseconds(queued), i * _packet);
            queued = step.Discard ? 0 : queued;
            cuts += step.Silence > TimeSpan.Zero ? 1 : 0;
            queued += step.Silence.TotalMilliseconds + _packet.TotalMilliseconds;
            speed = step.Speed;
        }

        return (queued, cuts);
    }
}
