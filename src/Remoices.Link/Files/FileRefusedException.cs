using Remoices.Link.Messages.Files;

namespace Remoices.Link.Files;

/// <summary>El otro PC no quiso el archivo, o no pudo guardarlo.</summary>
public sealed class FileRefusedException(FileProblem problem) : Exception($"El otro PC no guardó el archivo: {problem}.")
{
    public FileProblem Problem { get; } = problem;
}
