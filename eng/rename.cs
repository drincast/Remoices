// Cambia el nombre provisional del proyecto en carpetas, archivos y contenido.
// Uso:  dotnet run eng/rename.cs -- NombreNuevo
// Hazlo con el repositorio limpio (sin cambios pendientes) y revisa el resultado con "git diff".

using System.Diagnostics;
using System.Text.RegularExpressions;

const string OldName = "RemoteDevices";

if (args.Length != 1 || !Regex.IsMatch(args[0], "^[A-Z][A-Za-z0-9]+$"))
{
    Console.Error.WriteLine("Uso: dotnet run eng/rename.cs -- NombreNuevo (solo letras y números, empieza en mayúscula)");
    return 1;
}

string newName = args[0];
if (Git("status", "--porcelain").Length > 0)
{
    Console.Error.WriteLine("Hay cambios sin confirmar. Haz commit o descártalos antes de renombrar.");
    return 1;
}

string[] files = Git("ls-files").Split('\n', StringSplitOptions.RemoveEmptyEntries);
foreach (string file in files.Where(f => !f.EndsWith("rename.cs", StringComparison.Ordinal)))
{
    byte[] bytes = File.ReadAllBytes(file);
    if (!bytes.Contains((byte)0))
    {
        string text = File.ReadAllText(file);
        if (text.Contains(OldName, StringComparison.Ordinal))
        {
            File.WriteAllText(file, text.Replace(OldName, newName, StringComparison.Ordinal));
        }
    }

    string target = file.Replace(OldName, newName, StringComparison.Ordinal);
    if (target != file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(target) is { Length: > 0 } folder ? folder : ".");
        Git("mv", file, target);
    }
}

string script = File.ReadAllText("eng/rename.cs");
File.WriteAllText("eng/rename.cs", script.Replace($"OldName = \"{OldName}\"", $"OldName = \"{newName}\"", StringComparison.Ordinal));
Console.WriteLine($"Listo: {OldName} -> {newName}. Compila y corre las pruebas antes del commit.");
return 0;

static string Git(params string[] arguments)
{
    using Process process = Process.Start(new ProcessStartInfo("git", arguments) { RedirectStandardOutput = true })!;
    string output = process.StandardOutput.ReadToEnd();
    process.WaitForExit();
    return process.ExitCode == 0 ? output : throw new InvalidOperationException("git " + string.Join(' ', arguments));
}
