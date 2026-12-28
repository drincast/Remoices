namespace RemoteDevices.Video.Sound;

/// <summary>Donde se oye el sonido: el altavoz de este PC, o una prueba.</summary>
public interface ISoundOutput : IDisposable
{
    /// <summary>Añade sonido a la cola, sin esperar a que se oiga.</summary>
    /// <param name="samples">Dos canales intercalados, a 48 000 muestras por segundo.</param>
    /// <param name="time">Momento en que sonó, para distinguir un silencio de un retraso.</param>
    void Play(ReadOnlySpan<float> samples, TimeSpan time);
}
