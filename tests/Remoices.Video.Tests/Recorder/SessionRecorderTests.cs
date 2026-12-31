using System.Buffers.Binary;
using System.Diagnostics;
using Remoices.Core.Media;
using Remoices.Simulation;
using Remoices.Video.Recorder;

namespace Remoices.Video.Tests.Recorder;

public sealed class SessionRecorderTests : IDisposable
{
    private static readonly TimeSpan _frame = TimeSpan.FromMicroseconds(16_667);
    private static readonly TimeSpan _start = TimeSpan.FromHours(30); // el móvil lleva encendido más de un día
    private readonly string _folder = Directory.CreateTempSubdirectory("grabaciones").FullName;
    private readonly SessionRecorder _recorder = new();

    private string Target => Path.Combine(_folder, "móvil.mp4");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task Records_video_and_sound_without_changing_them()
    {
        SendAudioConfig();
        _ = _recorder.Start(Target);
        Send(Recording.Portrait, 0, 60);

        RecordingResult result = await _recorder.StopAsync();

        Assert.Equal([Target], result.Files);
        Assert.Null(result.Error);
        var file = new Mp4File(Target);
        Assert.Equal((540, 1200), file.Video.Size);
        Assert.Equal(60, file.Video.Samples.Count);
        Assert.True(file.Video.Samples[0].IsKeyFrame);
        AssertPattern(file.Video, Recording.Portrait);
        for (int i = 0; i < 60; i++)
        {
            Assert.Equal(i * _frame.TotalSeconds, file.Video.Samples[i].Time, 0.0001);
            Assert.Equal(Recording.Portrait.Frames[i].IsKeyFrame, file.Video.Samples[i].IsKeyFrame);
        }

        Assert.Equal(RecordedSound.Tone.Packets.Take(file.Audio.Samples.Count), file.Audio.Samples.Select(s => s.Data));
        Assert.InRange(file.Audio.Samples.Count, 45, 47); // un segundo
        Assert.True(file.Audio.Config.AsSpan().IndexOf(RecordedSound.Tone.Config) > 0);
        Assert.Equal(0, file.Audio.Samples[0].Time, 0.001);
        AssertPlayable(Target, "h264,540,1200", "aac,48000,2");
    }

    [Fact]
    public async Task Goes_on_in_another_file_when_the_phone_rotates()
    {
        SendAudioConfig();
        _ = _recorder.Start(Target);
        Send(Recording.Portrait, 0, 30);
        Send(Recording.Landscape, 30, 30);
        Send(Recording.Landscape, 60, 30); // la misma imagen desde el principio, como al cambiar la calidad

        RecordingResult result = await _recorder.StopAsync();

        Assert.Equal([Target, Path.Combine(_folder, "móvil (2).mp4")], result.Files);
        var first = new Mp4File(result.Files[0]);
        Assert.Equal(30, first.Video.Samples.Count);
        Assert.Equal(0.5, first.Video.End, 0.01);
        AssertPattern(first.Video, Recording.Portrait);
        var second = new Mp4File(result.Files[1]);
        Assert.Equal((1200, 540), second.Video.Size);
        Assert.Equal(60, second.Video.Samples.Count);
        AssertPattern(second.Video, Recording.Landscape);
        Assert.InRange(second.Audio.Samples[0].Time, 0, 0.03); // empieza a tiempo con su video
        AssertPlayable(result.Files[1], "h264,1200,540", "aac,48000,2");
    }

    [Fact]
    public async Task Waits_for_a_complete_picture()
    {
        VideoPacket[] packets = [.. VideoDecoderTests.Packets(Recording.Portrait)];
        _ = _recorder.Start(Target);
        _recorder.Add(packets[1] with { Size = (540, 1200) });
        Send(Recording.Portrait, 10, 5, sound: false);

        RecordingResult result = await _recorder.StopAsync();

        Mp4File file = new(Assert.Single(result.Files));
        Assert.Equal(5, file.Video.Samples.Count);
        Assert.Equal(0, file.Video.Samples[0].Time);
        Assert.DoesNotContain("soun", file.Tracks.Keys);
        AssertPlayable(Target, "h264,540,1200");
    }

    [Fact]
    public async Task Keeps_the_last_picture_until_it_is_stopped()
    {
        _ = _recorder.Start(Target);
        Send(Recording.Portrait, 0, 2, sound: false);
        await Task.Delay(400, TestContext.Current.CancellationToken);

        await _recorder.StopAsync();

        Assert.InRange(new Mp4File(Target).Video.End, 0.4, 5);
    }

    [Fact]
    public async Task Keeps_the_sound_in_time_when_a_part_is_missing()
    {
        SendAudioConfig();
        _ = _recorder.Start(Target);
        Send(Recording.Portrait, 0, 2, sound: false);
        foreach (int i in Enumerable.Range(0, 20).Concat(Enumerable.Range(50, 20)))
        {
            // Las horas del móvil tiemblan unos milisegundos; eso no debe notarse.
            SendAudio(i, _start + TimeSpan.FromSeconds(0.1) + (i * RecordedSound.PacketDuration) + TimeSpan.FromMilliseconds(i % 5));
        }

        await _recorder.StopAsync();

        IReadOnlyList<Mp4File.Sample> samples = new Mp4File(Target).Audio.Samples;
        Assert.Equal(40, samples.Count);
        Assert.Equal(0.1, samples[0].Time, 0.002);
        Assert.Equal(RecordedSound.PacketDuration.TotalSeconds, samples[18].Duration, 0.0001);
        Assert.Equal(0.1 + (50 * RecordedSound.PacketDuration.TotalSeconds), samples[20].Time, 0.01);
    }

    [Fact]
    public async Task Never_replaces_a_file()
    {
        await File.WriteAllTextAsync(Target, "mío", TestContext.Current.CancellationToken);
        _ = _recorder.Start(Target);
        Send(Recording.Portrait, 0, 2, sound: false);

        RecordingResult result = await _recorder.StopAsync();

        Assert.Equal([Path.Combine(_folder, "móvil (2).mp4")], result.Files);
        Assert.Equal("mío", await File.ReadAllTextAsync(Target, TestContext.Current.CancellationToken));
        Assert.Equal(2, Directory.GetFiles(_folder).Length);
    }

    [Fact]
    public async Task Leaves_nothing_when_nothing_arrived()
    {
        _ = _recorder.Start(Target);

        RecordingResult result = await _recorder.StopAsync();

        Assert.Empty(result.Files);
        Assert.Null(result.Error);
        Assert.Empty(Directory.GetFiles(_folder));
        Assert.Empty((await _recorder.StopAsync()).Files); // detenerla otra vez no hace nada
    }

    [Fact]
    public async Task Explains_when_it_cannot_write()
    {
        Task<RecordingResult> recording = _recorder.Start(Path.Combine(_folder, "no existe", "móvil.mp4"));
        Send(Recording.Portrait, 0, 2, sound: false);

        RecordingResult result = await recording; // termina sola

        Assert.NotNull(result.Error);
        Assert.Empty(result.Files);
        _ = _recorder.Start(Target); // y se puede volver a intentar
        Send(Recording.Portrait, 0, 2, sound: false);
        Assert.Equal([Target], (await _recorder.StopAsync()).Files);
    }

    [Fact]
    public async Task Saves_what_it_has_before_the_disk_is_full()
    {
        // El disco se llena entre la primera consulta y la segunda, vaya como vaya de rápido el hilo que escribe.
        int asked = 0;
        var recorder = new SessionRecorder(_ => ++asked == 1 ? 1_000_000_000 : 1000);
        Task<RecordingResult> recording = recorder.Start(Target);
        VideoPacket first = VideoDecoderTests.Packets(Recording.Portrait).First() with { Size = (540, 1200) };
        byte[] big = [0, 0, 0, 1, 0x41, .. Enumerable.Repeat((byte)1, 4_000_000)];
        recorder.Add(first with { Time = _start });
        for (int i = 1; i <= 8; i++)
        {
            recorder.Add(new VideoPacket(big, _start + (i * _frame), false) { Size = (540, 1200) });
        }

        RecordingResult result = await recording;

        Assert.NotNull(result.Error);
        Assert.Equal([Target], result.Files);
        Assert.Equal(5, new Mp4File(Target).Video.Samples.Count); // la segunda consulta llega con el quinto grande
    }

    private void SendAudioConfig() => _recorder.Add(new AudioPacket(RecordedSound.Tone.Config, default, IsConfig: true));

    private void SendAudio(int index, TimeSpan time) =>
        _recorder.Add(new AudioPacket(RecordedSound.Tone.Packets[index % RecordedSound.Tone.Packets.Count], time, IsConfig: false));

    /// <summary>Envía fotogramas de una grabación desde su principio, con el sonido que les toca.</summary>
    private void Send(Recording screen, int from, int count, bool sound = true)
    {
        int packet = (int)Math.Ceiling(from * _frame / RecordedSound.PacketDuration);
        foreach ((int i, VideoPacket frame) in VideoDecoderTests.Packets(screen).Take(count).Index())
        {
            TimeSpan time = (from + i) * _frame;
            _recorder.Add(frame with { Time = _start + time, Size = (screen.Width, screen.Height) });
            for (; sound && packet * RecordedSound.PacketDuration < time + _frame; packet++)
            {
                SendAudio(packet, _start + (packet * RecordedSound.PacketDuration));
            }
        }
    }

    /// <summary>Decodifica lo grabado, con la configuración que dice el archivo, y mira los colores.</summary>
    private static void AssertPattern(Mp4File.Track video, Recording screen)
    {
        byte[] mark = [0, 0, 0, 1];
        int sequence = BinaryPrimitives.ReadUInt16BigEndian(video.Config.AsSpan(6));
        int picture = BinaryPrimitives.ReadUInt16BigEndian(video.Config.AsSpan(9 + sequence));
        byte[] config = [.. mark, .. video.Config.AsSpan(8, sequence), .. mark, .. video.Config.AsSpan(11 + sequence, picture)];
        Assert.Equal(screen.Config, config);
        using var decoder = new VideoDecoder(VideoCodec.H264);
        int count = 0;
        foreach (Mp4File.Sample sample in video.Samples)
        {
            Assert.Equal(sample.Data.Length - 4, BinaryPrimitives.ReadInt32BigEndian(sample.Data));
            byte[] data = [.. count == 0 ? config : [], .. mark, .. sample.Data.AsSpan(4)];
            Assert.True(decoder.Send(new VideoPacket(data, default, sample.IsKeyFrame)));
            Assert.True(decoder.TryReceive(out YuvPicture image));
            VideoDecoderTests.AssertPattern(Pixels.From(image));
            count++;
        }
    }

    /// <summary>Si el PC tiene FFmpeg, le pregunta qué ve en el archivo y lo decodifica entero.</summary>
    private static void AssertPlayable(string path, params string[] streams)
    {
        try
        {
            string seen = Run("ffprobe", "-v", "error", "-show_entries", "stream=codec_name,width,height,sample_rate,channels", "-of", "csv=p=0", path);
            Assert.Equal(streams, seen.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()));
            Assert.Equal("", Run("ffmpeg", "-v", "warning", "-i", path, "-f", "null", "-"));
        }
        catch (System.ComponentModel.Win32Exception)
        {
            TestContext.Current.AddWarning("Sin ffprobe: el archivo solo se comprobó con el lector de estas pruebas.");
        }
    }

    private static string Run(string program, params string[] arguments)
    {
        using Process process = Process.Start(new ProcessStartInfo(program, arguments) { RedirectStandardOutput = true, RedirectStandardError = true })!;
        Task<string> errors = process.StandardError.ReadToEndAsync();
        string output = process.StandardOutput.ReadToEnd();
        return output + errors.Result;
    }
}
