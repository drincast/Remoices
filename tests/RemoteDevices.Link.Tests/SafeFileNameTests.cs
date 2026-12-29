using System.Text;
using RemoteDevices.Link.Files;

namespace RemoteDevices.Link.Tests;

public sealed class SafeFileNameTests
{
    [Theory]
    [InlineData("informe final.pdf", "informe final.pdf")]
    [InlineData("año nuevo 😀.txt", "año nuevo 😀.txt")]
    [InlineData(".gitignore", ".gitignore")]
    [InlineData("../../.bashrc", ".._.._.bashrc")]
    [InlineData("/etc/passwd", "_etc_passwd")]
    [InlineData(@"C:\Windows\win.ini", "C__Windows_win.ini")]
    [InlineData(@"..\..\x.exe", ".._.._x.exe")]
    [InlineData("foto.jpg:oculto.exe", "foto.jpg_oculto.exe")]
    [InlineData("a\0b\nc.txt", "a_b_c.txt")]
    [InlineData("foto\u202Egpj.exe", "foto_gpj.exe")]
    [InlineData("..", "archivo")]
    [InlineData("  ", "archivo")]
    [InlineData("", "archivo")]
    [InlineData("nota.txt. . ", "nota.txt")]
    [InlineData("CON", "_CON")]
    [InlineData("nul.txt", "_nul.txt")]
    [InlineData("NUL .tar.gz", "_NUL .tar.gz")]
    [InlineData("com1.log", "_com1.log")]
    [InlineData("LPT².log", "_LPT².log")]
    [InlineData("desktop.ini", "_desktop.ini")]
    [InlineData("COMIDA.txt", "COMIDA.txt")]
    public void Leaves_a_name_that_is_safe_anywhere(string given, string expected) => Assert.Equal(expected, SafeFileName.Clean(given));

    [Fact]
    public void Shortens_a_long_name_but_keeps_its_extension_and_whole_emojis()
    {
        string clean = SafeFileName.Clean(string.Concat(Enumerable.Repeat("😀", 300)) + ".docx");

        Assert.EndsWith("😀.docx", clean, StringComparison.Ordinal);
        Assert.InRange(Encoding.UTF8.GetByteCount(clean), 190, 200);
        Assert.InRange(Encoding.UTF8.GetByteCount(SafeFileName.Clean("a." + new string('x', 900))), 1, 200);
    }

    [Theory]
    [InlineData("XDG_DOWNLOAD_DIR=\"$HOME/Descargas\"", "/home/ana/Descargas")]
    [InlineData("# nada\nXDG_DOWNLOAD_DIR=\"/datos/Bajadas\"\n", "/datos/Bajadas")]
    [InlineData("XDG_DOWNLOAD_DIR=\"$HOME/\"", null)]
    [InlineData("XDG_MUSIC_DIR=\"$HOME/Música\"", null)]
    public void Finds_the_downloads_folder_of_a_linux_desktop(string content, string? expected)
    {
        using var folder = new TempFolder();
        string file = folder.File("user-dirs.dirs");
        File.WriteAllText(file, content);

        Assert.Equal(expected, DownloadsLocation.ReadLinux(file, "/home/ana"));
        Assert.Null(DownloadsLocation.ReadLinux(folder.File("no está"), "/home/ana"));
    }
}
