using System.Globalization;
using System.Text;
using Microsoft.Extensions.Logging;

namespace RemoteDevices.Core.Logging;

/// <summary>
/// Registro en archivo, uno por día. Sirve para diagnosticar fallas en el equipo de quien usa la app.
/// Un error al escribir (disco lleno, sin permiso) nunca tumba la aplicación.
/// </summary>
public sealed class FileLoggerProvider : ILoggerProvider
{
    private const string FilePattern = "app-*.log";

    private readonly Lock _gate = new();
    private readonly string _folder;
    private readonly LogLevel _minimumLevel;
    private readonly TimeProvider _time;

    public FileLoggerProvider(
        string folder,
        LogLevel minimumLevel = LogLevel.Information,
        int daysToKeep = 7,
        TimeProvider? time = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        _folder = folder;
        _minimumLevel = minimumLevel;
        _time = time ?? TimeProvider.System;
        DeleteOldFiles(daysToKeep);
    }

    public ILogger CreateLogger(string categoryName) => new FileLogger(this, categoryName);

    public void Dispose()
    {
        // Cada línea abre y cierra el archivo; no queda nada por liberar.
    }

    private void Write(LogLevel level, string category, string message, Exception? exception)
    {
        DateTimeOffset now = _time.GetLocalNow();
        var line = new StringBuilder()
            .Append(now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture))
            .Append(" [").Append(level).Append("] ")
            .Append(category).Append(": ").Append(message).AppendLine();
        if (exception is not null)
        {
            line.Append(exception).AppendLine();
        }

        string file = Path.Combine(_folder, $"app-{now:yyyyMMdd}.log");
        lock (_gate)
        {
            try
            {
                Directory.CreateDirectory(_folder);
                File.AppendAllText(file, line.ToString());
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // Sin registro se puede seguir trabajando.
            }
        }
    }

    private void DeleteOldFiles(int daysToKeep)
    {
        try
        {
            if (!Directory.Exists(_folder))
            {
                return;
            }

            DateTime limit = _time.GetUtcNow().UtcDateTime.AddDays(-daysToKeep);
            foreach (string file in Directory.EnumerateFiles(_folder, FilePattern))
            {
                if (File.GetLastWriteTimeUtc(file) < limit)
                {
                    File.Delete(file);
                }
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // La limpieza se reintenta en el próximo arranque.
        }
    }

    private sealed class FileLogger(FileLoggerProvider owner, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) =>
            logLevel != LogLevel.None && logLevel >= owner._minimumLevel;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
            {
                owner.Write(logLevel, category, formatter(state, exception), exception);
            }
        }
    }
}
