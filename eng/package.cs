// Crea los paquetes para Windows y Linux en artifacts/: dotnet run eng/package.cs
// Con el SDK de Android y una clave para firmar (ver docs/development.md) crea también el APK.
// No hace falta tener .NET instalado en el PC donde se usen.
using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

string root = Run("git", "rev-parse", "--show-toplevel").Trim();
XDocument properties = XDocument.Load(Path.Combine(root, "Directory.Build.props"));
string version = properties.Descendants("VersionPrefix").Single().Value;
string androidVersion = properties.Descendants("AndroidVersion").Single().Value;
string output = Path.Combine(root, "artifacts");
if (Directory.Exists(output))
{
    Directory.Delete(output, recursive: true);
}

Directory.CreateDirectory(output);
string bundle = Path.Combine(output, "remoices.bundle");
Run("git", "-C", root, "bundle", "create", bundle, "HEAD", "--branches", "--tags");
string readme = File.ReadAllText(Path.Combine(root, "docs", "user-guide.txt"))
    .Replace("{version}", version, StringComparison.Ordinal)
    .Replace("{androidVersion}", androidVersion, StringComparison.Ordinal)
    .ReplaceLineEndings("\r\n");

foreach ((string runtime, string system) in new[] { ("win-x64", "windows"), ("linux-x64", "linux") })
{
    string name = $"Remoices-{version}-{system}";
    string folder = Path.Combine(output, name);
    Publish("Remoices.Viewer", runtime, folder, "-p:PublishSingleFile=true");

    // El agente va en su carpeta, para copiarla entera al PC que se va a manejar. Native AOT solo compila para el sistema
    // en el que corre; para el otro sale un solo archivo con .NET dentro, que funciona igual y pesa más.
    bool native = system == "windows" ? OperatingSystem.IsWindows() : OperatingSystem.IsLinux();
    string agent = Path.Combine(folder, "agente");
    Publish("Remoices.Agent", runtime, agent, native
        ? ["-p:PublishAot=true"]
        : ["-p:PublishAot=false", "-p:PublishTrimmed=true", "-p:PublishSingleFile=true", "-p:EnableCompressionInSingleFile=true"]);

    AddTexts(folder);
    AddTexts(agent);
    File.Copy(bundle, Path.Combine(folder, Path.GetFileName(bundle)));
    string zip = folder + ".zip";
    ZipFile.CreateFromDirectory(folder, zip, CompressionLevel.SmallestSize, includeBaseDirectory: true);
    Console.WriteLine($"{zip}: {new FileInfo(zip).Length / 1048576.0:F1} MB");
}

if (Environment.GetEnvironmentVariable("ANDROID_HOME") is null || Environment.GetEnvironmentVariable("REMOICES_KEYSTORE") is null)
{
    Console.WriteLine("Sin APK: faltan ANDROID_HOME o REMOICES_KEYSTORE.");
}
else
{
    string android = Path.Combine(root, "android");
    Run(Path.Combine(android, OperatingSystem.IsWindows() ? "gradlew.bat" : "gradlew"), "-p", android, ":app:lintRelease", ":app:assembleRelease");
    string apk = Path.Combine(output, $"Remoices-{androidVersion}.apk");
    File.Copy(Path.Combine(android, "app", "build", "outputs", "apk", "release", "app-release.apk"), apk);
    Console.WriteLine($"{apk}: {new FileInfo(apk).Length / 1048576.0:F1} MB");
}

void Publish(string project, string runtime, string folder, params string[] options)
{
    Run("dotnet",
        ["publish", Path.Combine(root, "src", project), "-c", "Release", "-r", runtime, "--self-contained", "-p:DebugType=none", "-o", folder, .. options]);

    // Símbolos para depurar: pesan más que los programas y aquí no sirven.
    foreach (string symbols in Directory.GetFiles(folder).Where(f => Path.GetExtension(f) is ".pdb" or ".dbg"))
    {
        File.Delete(symbols);
    }
}

void AddTexts(string folder)
{
    foreach (string file in new[] { "LICENSE", "NOTICE", "THIRD-PARTY-NOTICES.md" })
    {
        File.Copy(Path.Combine(root, file), Path.Combine(folder, file));
    }

    string licenses = Directory.CreateDirectory(Path.Combine(folder, "licenses")).FullName;
    foreach (string file in Directory.GetFiles(Path.Combine(root, "licenses")))
    {
        File.Copy(file, Path.Combine(licenses, Path.GetFileName(file)));
    }

    File.WriteAllText(Path.Combine(folder, "README.txt"), readme, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
}

static string Run(string program, params string[] arguments)
{
    using Process process = Process.Start(new ProcessStartInfo(program, arguments) { RedirectStandardOutput = true })!;
    string text = process.StandardOutput.ReadToEnd();
    process.WaitForExit();
    return process.ExitCode == 0
        ? text
        : throw new InvalidOperationException($"Falló '{program} {string.Join(' ', arguments)}':\n{text}");
}
