// Baja los binarios de terceros que usa la app: dotnet run eng/fetch-dependencies.cs
// Cada uno viene de su publicación oficial, con versión fija, y se comprueba su SHA-256.
// Solo se baja lo que falta. Quedan en third_party/bin/, fuera de git.
using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;

const string Scrcpy = "https://github.com/Genymobile/scrcpy/releases/download/v5.1/";
const string FFmpegLinux = "ffmpeg-n9.1-7-gb19b76de55-linux64-lgpl-shared-9.1";

string root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(ScriptPath())!, ".."));
string output = Path.Combine(root, "third_party", "bin");
string[] windowsLibraries = ["avcodec-63.dll", "avutil-61.dll", "swresample-7.dll"];
string[] linuxLibraries = ["libavcodec.so.63", "libavutil.so.61", "libswresample.so.7"];
using var http = new HttpClient();

// Programa que captura y comprime la pantalla dentro del móvil. Apache 2.0.
await FetchAsync(
    Scrcpy + "scrcpy-server-v5.1",
    "7adb82c9634e015df3b34d7eef44a2a0fde4cd2a5d302a886e438e47f15c1739",
    "scrcpy-server",
    (download, folder) => File.WriteAllBytes(Path.Combine(folder, "scrcpy-server"), File.ReadAllBytes(download)));

// FFmpeg para Windows: las librerías LGPL que acompañan a scrcpy. No se usa nada más de ese archivo.
await FetchAsync(
    Scrcpy + "scrcpy-win64-v5.1.zip",
    "c605b06a5875f54dcceecc499dcee0eca0e3102ecfacf738660c12dbcbdc78d4",
    "windows",
    (download, folder) =>
    {
        using ZipArchive zip = ZipFile.OpenRead(download);
        foreach (string name in windowsLibraries)
        {
            zip.Entries.Single(e => e.Name == name).ExtractToFile(Path.Combine(folder, name), overwrite: true);
        }
    });

if (!TarOpensXz())
{
    Console.WriteLine("linux: el tar de este Windows no abre xz. Aquí no hace falta; solo sirve para crear el paquete de Linux.");
    return;
}

// FFmpeg para Linux: compilación LGPL de BtbN, enlazada desde ffmpeg.org.
await FetchAsync(
    $"https://github.com/BtbN/FFmpeg-Builds/releases/download/autobuild-2026-11-30-12-45/{FFmpegLinux}.tar.xz",
    "aa4a7da5ba80ffa819dd4eed785a40a5b3e28b513d72e48670208ec8f2afbbfc",
    "linux",
    (download, folder) =>
    {
        // .NET no abre xz; tar viene con el sistema.
        string unpacked = Directory.CreateTempSubdirectory("ffmpeg-").FullName;
        try
        {
            using Process tar = Process.Start("tar", ["-xf", download, "-C", unpacked]);
            tar.WaitForExit();
            if (tar.ExitCode != 0)
            {
                throw new InvalidOperationException("tar no pudo abrir el archivo de FFmpeg.");
            }

            foreach (string name in linuxLibraries)
            {
                // En el paquete ese nombre es un enlace al archivo real.
                string link = Path.Combine(unpacked, FFmpegLinux, "lib", name);
                string file = File.ResolveLinkTarget(link, returnFinalTarget: true)?.FullName ?? link;
                File.Copy(file, Path.Combine(folder, name), overwrite: true);
            }
        }
        finally
        {
            Directory.Delete(unpacked, recursive: true);
        }
    });

async Task FetchAsync(string url, string sha256, string name, Action<string, string> install)
{
    // La marca guarda el SHA-256 instalado: si aquí cambia la versión, se vuelve a bajar.
    string folder = name == "scrcpy-server" ? Path.Combine(output, "android") : Path.Combine(output, name);
    string mark = Path.Combine(folder, ".sha256");
    if (File.Exists(mark) && File.ReadAllText(mark) == sha256)
    {
        Console.WriteLine($"{name}: ya está");
        return;
    }

    Console.WriteLine($"{name}: bajando {url}");
    string download = Path.GetTempFileName();
    try
    {
        await using (Stream source = await http.GetStreamAsync(url))
        await using (FileStream file = File.Create(download))
        {
            await source.CopyToAsync(file);
        }

        await using (FileStream file = File.OpenRead(download))
        {
            string actual = Convert.ToHexStringLower(await SHA256.HashDataAsync(file));
            if (actual != sha256)
            {
                throw new InvalidOperationException($"{url} no coincide con el SHA-256 esperado: {actual}");
            }
        }

        Directory.CreateDirectory(folder);
        install(download, folder);
        await File.WriteAllTextAsync(mark, sha256);
    }
    finally
    {
        File.Delete(download);
    }
}

// El tar de Windows 10 no trae xz, y el de un Windows 11 al día sí. Se ve en lo que dice de su versión.
static bool TarOpensXz()
{
    if (!OperatingSystem.IsWindows())
    {
        return true;
    }

    using Process tar = Process.Start(new ProcessStartInfo("tar", "--version") { RedirectStandardOutput = true })!;
    string version = tar.StandardOutput.ReadToEnd();
    tar.WaitForExit();
    return !version.Contains("bsdtar", StringComparison.Ordinal) || version.Contains("liblzma", StringComparison.Ordinal);
}

static string ScriptPath([System.Runtime.CompilerServices.CallerFilePath] string path = "") => path;
