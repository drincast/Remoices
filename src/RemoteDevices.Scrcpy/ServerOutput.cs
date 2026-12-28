using System.Text;
using Microsoft.Extensions.Logging;

namespace RemoteDevices.Scrcpy;

/// <summary>Lee lo que escribe el programa del móvil. Mientras no termine, el programa sigue vivo.</summary>
internal sealed class ServerOutput : IAsyncDisposable
{
    private const string ErrorMark = "ERROR: ";
    private readonly Stream _stream;
    private readonly ILogger _log;

    public ServerOutput(Stream stream, ILogger log)
    {
        _stream = stream;
        _log = log;
        Finished = ReadAsync();
    }

    public Task Finished { get; }

    /// <summary>Lo que explica mejor un fallo: el primer error, o si no hay, la última línea.</summary>
    public string? Problem => FirstError ?? LastLine;

    public string? FirstError { get; private set; }

    private string? LastLine { get; set; }

    public async ValueTask DisposeAsync()
    {
        await _stream.DisposeAsync().ConfigureAwait(false);
        await Finished.ConfigureAwait(false);
    }

    private async Task ReadAsync()
    {
        try
        {
            using var reader = new StreamReader(_stream, Encoding.UTF8);
            while (await reader.ReadLineAsync().ConfigureAwait(false) is { } line)
            {
                if (line.Length == 0)
                {
                    continue;
                }

                _log.LogInformation("Móvil: {Line}", line);
                LastLine = line;
                int error = line.IndexOf(ErrorMark, StringComparison.Ordinal);
                if (error >= 0)
                {
                    FirstError ??= line[(error + ErrorMark.Length)..];
                }
            }
        }
        catch (Exception error) when (error is IOException or ObjectDisposedException)
        {
            // Se cerró la conexión con adb.
        }
    }
}
