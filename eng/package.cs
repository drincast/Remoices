// Crea los paquetes para Windows y Linux en artifacts/: dotnet run eng/package.cs
// No hace falta tener .NET instalado en el PC donde se usen.
using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

string root = Run("git", "rev-parse", "--show-toplevel").Trim();
string version = XDocument.Load(Path.Combine(root, "Directory.Build.props")).Descendants("VersionPrefix").Single().Value;
string output = Path.Combine(root, "artifacts");
if (Directory.Exists(output))
{
    Directory.Delete(output, recursive: true);
}

Directory.CreateDirectory(output);
string bundle = Path.Combine(output, "remote-devices.bundle");
Run("git", "-C", root, "bundle", "create", bundle, "HEAD", "--branches", "--tags");
string readme = File.ReadAllText(Path.Combine(root, "eng", "LEEME.txt"))
    .Replace("{version}", version, StringComparison.Ordinal)
    .ReplaceLineEndings("\r\n");

foreach ((string runtime, string system) in new[] { ("win-x64", "windows"), ("linux-x64", "linux") })
{
    string name = $"RemoteDevices-{version}-{system}";
    string folder = Path.Combine(output, name);
    Run(
        "dotnet", "publish", Path.Combine(root, "src", "RemoteDevices.Viewer"), "-c", "Release", "-r", runtime,
        "--self-contained", "-p:PublishSingleFile=true", "-p:DebugType=none", "-o", folder);

    // Símbolos de las librerías nativas: pesan más que la app y aquí no sirven.
    foreach (string symbols in Directory.GetFiles(folder, "*.pdb"))
    {
        File.Delete(symbols);
    }

    foreach (string file in new[] { "LICENSE", "NOTICE", "THIRD-PARTY-NOTICES.md" })
    {
        File.Copy(Path.Combine(root, file), Path.Combine(folder, file));
    }

    string licenses = Directory.CreateDirectory(Path.Combine(folder, "licenses")).FullName;
    foreach (string file in Directory.GetFiles(Path.Combine(root, "licenses")))
    {
        File.Copy(file, Path.Combine(licenses, Path.GetFileName(file)));
    }

    File.Copy(bundle, Path.Combine(folder, Path.GetFileName(bundle)));
    File.WriteAllText(Path.Combine(folder, "LEEME.txt"), readme, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    string zip = folder + ".zip";
    ZipFile.CreateFromDirectory(folder, zip, CompressionLevel.SmallestSize, includeBaseDirectory: true);
    Console.WriteLine($"{zip}: {new FileInfo(zip).Length / 1048576.0:F1} MB");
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
