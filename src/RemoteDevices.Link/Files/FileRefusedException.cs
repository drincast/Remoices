using RemoteDevices.Link.Messages.Files;

namespace RemoteDevices.Link.Files;

/// <summary>El otro PC no quiso el archivo, o no pudo guardarlo.</summary>
public sealed class FileRefusedException(FileProblem problem) : Exception($"El otro PC no guardó el archivo: {problem}.")
{
    public FileProblem Problem { get; } = problem;
}
