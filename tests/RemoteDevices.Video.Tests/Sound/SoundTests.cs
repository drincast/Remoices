using RemoteDevices.Core.Media;
using RemoteDevices.Simulation;
using RemoteDevices.Video.Sound;

namespace RemoteDevices.Video.Tests.Sound;

public sealed class SoundTests
{
    [Fact]
    public void Decodes_each_channel_on_its_side()
    {
        float[] samples = Decode();

        Assert.InRange(Frequency(samples, 0), 435, 445);
        Assert.InRange(Frequency(samples, 1), 875, 885);
    }

    [Fact]
    public void Recovers_after_a_damaged_packet()
    {
        using var decoder = new AacDecoder(RecordedSound.Tone.Config);
        byte[] noise = new byte[300];
        new Random(3).NextBytes(noise);

        decoder.Decode(noise);
        decoder.Decode([]);

        Assert.Equal(1024 * 2, decoder.Decode(RecordedSound.Tone.Packets[0]).Length);
    }

    [Fact]
    public async Task Plays_and_copies_what_arrives()
    {
        var output = new Output();
        var copy = new Copy();

        await SoundPlayer.PlayAsync(new Source(), () => output, Assert.Fail, copy, TestContext.Current.CancellationToken);

        Assert.Equal(RecordedSound.Tone.Packets.Count * 1024 * 2, output.Samples);
        Assert.Equal(RecordedSound.Tone.Packets.Count + 1, copy.Count);
        Assert.True(output.IsClosed);
    }

    [Fact]
    public async Task Keeps_reading_when_there_is_no_speaker()
    {
        var problems = new List<string>();
        var copy = new Copy();

        await SoundPlayer.PlayAsync(
            new Source(), () => throw new VideoException("sin altavoz"), problems.Add, copy, TestContext.Current.CancellationToken);

        Assert.Equal(["sin altavoz"], problems);
        Assert.Equal(RecordedSound.Tone.Packets.Count + 1, copy.Count);
    }

    [Fact]
    public async Task Speaker_plays_at_the_pace_of_real_time()
    {
        float[] second = Decode()[..(AacDecoder.SampleRate * AacDecoder.Channels / 5)];
        using var speaker = new Speaker("dummy"); // un altavoz de SDL que no suena

        speaker.Play(second, TimeSpan.FromSeconds(1));
        Assert.InRange(speaker.Queued.TotalMilliseconds, 150, 260);

        await Task.Delay(500, TestContext.Current.CancellationToken);
        Assert.Equal(TimeSpan.Zero, speaker.Queued);
    }

    [Fact]
    public void Says_when_there_is_no_speaker() => Assert.Throws<VideoException>(() => new Speaker("no-existe"));

    private static float[] Decode()
    {
        using var decoder = new AacDecoder(RecordedSound.Tone.Config);
        var samples = new List<float>();
        foreach (byte[] packet in RecordedSound.Tone.Packets)
        {
            samples.AddRange(decoder.Decode(packet));
        }

        return [.. samples];
    }

    /// <summary>Cuenta las veces que la onda sube y pasa por cero, durante un segundo y sin contar el principio.</summary>
    private static int Frequency(float[] samples, int channel)
    {
        float[] side = [.. samples.Where((_, i) => i % 2 == channel).Skip(10_000).Take(AacDecoder.SampleRate)];
        return side.Zip(side.Skip(1)).Count(pair => pair.First < 0 && pair.Second >= 0);
    }

    private sealed class Source : IAudioSource
    {
        private int _next = -1;

        public ValueTask<AudioPacket?> ReadAsync(CancellationToken cancellation = default)
        {
            int index = _next++;
            AudioPacket? packet = index < 0 ? new AudioPacket(RecordedSound.Tone.Config, default, IsConfig: true)
                : index < RecordedSound.Tone.Packets.Count
                    ? new AudioPacket(RecordedSound.Tone.Packets[index], index * RecordedSound.PacketDuration, IsConfig: false)
                    : null;
            return ValueTask.FromResult(packet);
        }
    }

    private sealed class Output : ISoundOutput
    {
        public int Samples { get; private set; }

        public bool IsClosed { get; private set; }

        public void Play(ReadOnlySpan<float> samples, TimeSpan time) => Samples += samples.Length;

        public void Dispose() => IsClosed = true;
    }

    private sealed class Copy : IPacketSink
    {
        public int Count { get; private set; }

        public void Add(in VideoPacket packet) => Assert.Fail("No hay video.");

        public void Add(in AudioPacket packet) => Count++;
    }
}
