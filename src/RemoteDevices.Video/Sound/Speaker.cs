using RemoteDevices.Core;
using SDL;
using static SDL.SDL3;

namespace RemoteDevices.Video.Sound;

/// <summary>El altavoz de este PC, a través de SDL. Si la persona cambia de altavoz o de audífonos, SDL lo sigue.</summary>
public sealed unsafe class Speaker : ISoundOutput
{
    private const int BytesPerSecond = AacDecoder.SampleRate * AacDecoder.Channels * sizeof(float);
    private const float LittleChange = 0.0005f;
    private readonly SoundQueue _queue = new();
    private SDL_AudioStream* _stream;
    private float _speed = 1;

    /// <param name="driver">Salida de SDL que se debe usar. Null deja que SDL elija.</param>
    public Speaker(string? driver = null)
    {
        SDL_SetHint(SDL_HINT_NO_SIGNAL_HANDLERS, "1"u8); // Ctrl+C lo atiende la app
        SDL_SetHint(SDL_HINT_APP_NAME, ProductInfo.Name); // así aparece en el control de volumen
        if (driver is not null)
        {
            SDL_SetHint(SDL_HINT_AUDIO_DRIVER, driver);
        }

        if (!SDL_InitSubSystem(SDL_InitFlags.SDL_INIT_AUDIO))
        {
            throw Failure();
        }

        var format = new SDL_AudioSpec { format = SDL_AUDIO_F32, channels = AacDecoder.Channels, freq = AacDecoder.SampleRate };
        _stream = SDL_OpenAudioDeviceStream(SDL_AUDIO_DEVICE_DEFAULT_PLAYBACK, &format, null, 0);
        if (_stream is null || !SDL_ResumeAudioStreamDevice(_stream))
        {
            VideoException error = Failure();
            SDL_DestroyAudioStream(_stream);
            SDL_QuitSubSystem(SDL_InitFlags.SDL_INIT_AUDIO);
            throw error;
        }
    }

    /// <summary>Lo que falta por oír.</summary>
    public TimeSpan Queued => TimeSpan.FromSeconds((double)Math.Max(0, SDL_GetAudioStreamQueued(_stream)) / BytesPerSecond);

    public void Play(ReadOnlySpan<float> samples, TimeSpan time)
    {
        ObjectDisposedException.ThrowIf(_stream is null, this);
        SoundStep step = _queue.Next(Queued, time);
        if (step.Discard)
        {
            SDL_ClearAudioStream(_stream);
        }

        if (step.Silence > TimeSpan.Zero)
        {
            Put(new float[(int)(step.Silence.TotalSeconds * AacDecoder.SampleRate) * AacDecoder.Channels]);
        }

        if (Math.Abs(step.Speed - _speed) >= LittleChange)
        {
            _speed = (float)step.Speed;
            SDL_SetAudioStreamFrequencyRatio(_stream, _speed);
        }

        Put(samples);
    }

    public void Dispose()
    {
        if (_stream is not null)
        {
            SDL_DestroyAudioStream(_stream); // cierra también el altavoz
            _stream = null;
            SDL_QuitSubSystem(SDL_InitFlags.SDL_INIT_AUDIO);
        }
    }

    private static VideoException Failure() => new($"No se pudo usar el altavoz del PC: {SDL_GetError()}");

    private void Put(ReadOnlySpan<float> samples)
    {
        fixed (float* data = samples)
        {
            SDL_PutAudioStreamData(_stream, (nint)data, samples.Length * sizeof(float));
        }
    }
}
