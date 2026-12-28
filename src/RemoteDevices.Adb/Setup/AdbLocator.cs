namespace RemoteDevices.Adb.Setup;

/// <summary>Busca el programa adb en este PC.</summary>
public sealed class AdbLocator(string toolsFolder, Func<string, string?>? readVariable = null)
{
    private readonly Func<string, string?> _readVariable = readVariable ?? Environment.GetEnvironmentVariable;

    public static string FileName => OperatingSystem.IsWindows() ? "adb.exe" : "adb";

    /// <summary>Carpeta donde la app guarda su propia copia, si el usuario la descarga desde ella.</summary>
    public string ToolsFolder { get; } = toolsFolder;

    public string? Find() => Candidates().FirstOrDefault(File.Exists);

    private IEnumerable<string> Candidates()
    {
        yield return Path.Combine(ToolsFolder, "platform-tools", FileName);

        foreach (string variable in new[] { "ANDROID_HOME", "ANDROID_SDK_ROOT" })
        {
            if (_readVariable(variable) is { Length: > 0 } sdk)
            {
                yield return Path.Combine(sdk, "platform-tools", FileName);
            }
        }

        foreach (string folder in (_readVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            // En Windows una entrada del PATH puede venir entre comillas.
            yield return Path.Combine(folder.Trim('"'), FileName);
        }

        // Carpeta habitual de Android Studio.
        if (OperatingSystem.IsWindows())
        {
            if (_readVariable("LOCALAPPDATA") is { Length: > 0 } local)
            {
                yield return Path.Combine(local, "Android", "Sdk", "platform-tools", FileName);
            }
        }
        else if (_readVariable("HOME") is { Length: > 0 } home)
        {
            yield return Path.Combine(home, "Android", "Sdk", "platform-tools", FileName);
        }
    }
}
