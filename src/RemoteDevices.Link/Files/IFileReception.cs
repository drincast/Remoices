using RemoteDevices.Link.Messages.Files;

namespace RemoteDevices.Link.Files;

/// <summary>A quién se le cuenta lo que llega. Los avisos salen de cualquier hilo, y siempre de uno en uno.</summary>
public interface IFileReception
{
    /// <summary>Decide si se guarda.</summary>
    /// <param name="name">Ya limpio.</param>
    /// <param name="size">En bytes.</param>
    /// <param name="withdrawn">Quien lo enviaba se arrepintió, o se cortó la conexión.</param>
    Task<bool> AcceptAsync(string name, long size, CancellationToken withdrawn);

    /// <summary>Cuánto lleva.</summary>
    void Advanced(long bytes);

    /// <param name="name">Con qué nombre quedó.</param>
    void Saved(string name);

    /// <param name="problem">Null si se arrepintió quien lo enviaba o se cortó la conexión.</param>
    void Stopped(FileProblem? problem);
}
