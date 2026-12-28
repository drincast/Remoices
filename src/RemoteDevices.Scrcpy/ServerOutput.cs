using System.Text;
using Microsoft.Extensions.Logging;

namespace RemoteDevices.Scrcpy;

/// <summary>Lee lo que escribe el programa del móvil. Mientras no termine, el programa sigue vivo.</summary>
internal sealed class ServerOutput : IAsyncDisposable
{
    private const string ErrorMark = "ERROR: ";

    // Así lo dice Android cuando no deja simular toques. Pasa sobre todo en móviles Xiaomi.
    private const string InputBlockedMark = "INJECT_EVENTS permission";

    // Dice qué carácter escribió la persona. Eso no va al registro.
    private const string TypedMark = "Could not inject char";
    private readonly Stream _stream;
    private readonly ILogger _log;
    private readonly TaskCompletionSource _inputBlocked = new(TaskCreationOptions.RunContinuationsAsynchronously);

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

    /// <summary>Termina si el móvil avisa que no deja que lo manejen.</summary>
    public Task InputBlocked => _inputBlocked.Task;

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

                if (line.Contains(TypedMark, StringComparison.Ordinal))
                {
                    _log.LogInformation("Móvil: no pudo escribir un carácter");
                    continue;
                }

                _log.LogInformation("Móvil: {Line}", line);
                LastLine = line;
                if (line.Contains(InputBlockedMark, StringComparison.Ordinal))
                {
                    _inputBlocked.TrySetResult();
                    continue; // el video sigue bien: no es el motivo si luego se corta
                }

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
