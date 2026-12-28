using Microsoft.Extensions.Logging;
using RemoteDevices.Core.Logging;

namespace RemoteDevices.Core.Tests;

public sealed class FileLoggerProviderTests
{
    [Fact]
    public void Writes_message_and_exception_to_the_daily_file()
    {
        using var folder = new TempFolder();
        using var provider = new FileLoggerProvider(folder.Path);

        provider.CreateLogger("Prueba").LogError(new InvalidOperationException("detalle"), "Falló {Step}", "algo");

        string text = File.ReadAllText(Assert.Single(Directory.GetFiles(folder.Path)));
        Assert.Contains("[Error] Prueba: Falló algo", text, StringComparison.Ordinal);
        Assert.Contains("detalle", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Ignores_messages_below_the_minimum_level()
    {
        using var folder = new TempFolder();
        using var provider = new FileLoggerProvider(folder.Path, LogLevel.Warning);

        provider.CreateLogger("Prueba").LogInformation("no debe quedar");

        Assert.Empty(Directory.GetFiles(folder.Path));
    }

    [Fact]
    public void Deletes_only_old_log_files()
    {
        using var folder = new TempFolder();
        string oldLog = Path.Combine(folder.Path, "app-20200101.log");
        string recentLog = Path.Combine(folder.Path, "app-20991231.log");
        string otherFile = Path.Combine(folder.Path, "notas.txt");
        foreach (string file in new[] { oldLog, recentLog, otherFile })
        {
            File.WriteAllText(file, "x");
        }

        File.SetLastWriteTimeUtc(oldLog, DateTime.UtcNow.AddDays(-30));
        File.SetLastWriteTimeUtc(otherFile, DateTime.UtcNow.AddDays(-30));

        using var provider = new FileLoggerProvider(folder.Path, daysToKeep: 7);

        Assert.False(File.Exists(oldLog));
        Assert.True(File.Exists(recentLog));
        Assert.True(File.Exists(otherFile));
    }

    [Fact]
    public void Does_not_throw_when_the_folder_cannot_be_created()
    {
        using var folder = new TempFolder();
        string blocked = Path.Combine(folder.Path, "archivo");
        File.WriteAllText(blocked, "x");
        using var provider = new FileLoggerProvider(Path.Combine(blocked, "logs"));

        provider.CreateLogger("Prueba").LogError("no debe lanzar");
    }
}
