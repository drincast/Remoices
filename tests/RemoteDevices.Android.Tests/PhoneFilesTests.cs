using System.Diagnostics;
using System.Security.Cryptography;
using RemoteDevices.Adb;
using RemoteDevices.Android.Files;
using RemoteDevices.Simulation;

namespace RemoteDevices.Android.Tests;

public sealed class PhoneFilesTests : IAsyncDisposable
{
    private const string Folder = PhoneFiles.Folder + "/";

    private readonly FakeAdbServer _server = new();
    private readonly FakePhone _phone = new("A1");
    private readonly PhoneFiles _files;
    private readonly AppInstaller _installer;

    public PhoneFilesTests()
    {
        _server.Plug(_phone);
        var adb = new AdbClient(new AdbEndpoint("127.0.0.1", _server.Port));
        _files = new PhoneFiles(adb);
        _installer = new AppInstaller(adb);
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public ValueTask DisposeAsync() => _server.DisposeAsync();

    [Fact]
    public async Task Keeps_both_files_when_the_name_is_taken()
    {
        byte[] old = _phone.Files[Folder + "foto.jpg"] = [1];
        byte[] content = RandomNumberGenerator.GetBytes(300_000);
        var progress = new LastValue();

        string first = await _files.SendAsync("A1", "foto.jpg", new MemoryStream(content), progress, Cancellation);
        string second = await _files.SendAsync("A1", "foto.jpg", new MemoryStream(content), null, Cancellation);

        Assert.Equal(("foto (1).jpg", "foto (2).jpg"), (first, second));
        Assert.Same(old, _phone.Files[Folder + "foto.jpg"]);
        Assert.Equal(content, _phone.Files[Folder + "foto (1).jpg"]);
        Assert.Equal(3, _phone.Files.Count); // sin temporales
        Assert.Equal(content.Length, progress.Value);
        Assert.Contains(_phone.Commands, c => c.EndsWith("'file:///sdcard/Download/foto%20%281%29.jpg'", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("it's; $(reboot) `x`.txt", "it's; $(reboot) `x`.txt")]
    [InlineData("a:b?c.txt", "a_b_c.txt")]
    [InlineData("..", "archivo")]
    public async Task Accepts_any_name(string name, string expected)
    {
        Assert.Equal(expected, await _files.SendAsync("A1", name, new MemoryStream([1]), null, Cancellation));
        Assert.Contains(Folder + expected, _phone.Files.Keys);
    }

    [Fact]
    public void Shortens_long_names_but_keeps_the_extension()
    {
        string name = PhoneFileName.Clean(string.Concat(Enumerable.Repeat("😀", 100)) + ".jpeg");

        Assert.EndsWith("😀.jpeg", name, StringComparison.Ordinal);
        Assert.InRange(System.Text.Encoding.UTF8.GetByteCount(name), 190, 200);
    }

    [Fact]
    public async Task Leaves_nothing_behind_when_cancelled()
    {
        using var stop = new CancellationTokenSource();
        var cancelHalfway = new Callback(sent =>
        {
            if (sent > 200_000)
            {
                stop.Cancel();
            }
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _files.SendAsync("A1", "video.mp4", new MemoryStream(new byte[5_000_000]), cancelHalfway, stop.Token));

        Assert.Empty(_phone.Files);
        Assert.Contains(_phone.Commands, c => c.StartsWith("rm -f '/sdcard/Download/.remotedevices-", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Installs_an_app_without_changing_it()
    {
        byte[] apk = RandomNumberGenerator.GetBytes(500_000);

        await _installer.InstallAsync("A1", new MemoryStream(apk), null, Cancellation);

        Assert.Equal(apk, Assert.Single(_phone.InstalledApps));
        Assert.Empty(_phone.Files);
    }

    [Fact]
    public async Task Tells_why_android_rejected_an_app()
    {
        _phone.InstallAnswer = "Failure [INSTALL_FAILED_VERSION_DOWNGRADE: Downgrade detected: Update version code 1]";

        AppInstallException error = await Assert.ThrowsAsync<AppInstallException>(
            () => _installer.InstallAsync("A1", new MemoryStream([1]), null, Cancellation));

        Assert.Equal("INSTALL_FAILED_VERSION_DOWNGRADE", error.Code);
    }

    /// <summary>La orden real en un intérprete real: el móvil simulado solo la imita.</summary>
    [Fact]
    public async Task The_rename_command_never_replaces_a_file()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Necesita un intérprete como el de Android.");
        string folder = Directory.CreateTempSubdirectory("remotedevices").FullName;
        string source = Path.Combine(folder, "nuevo.tmp");
        string target = Path.Combine(folder, "it's; $(touch x) `y`.txt");
        await File.WriteAllTextAsync(source, "nuevo", Cancellation);

        Assert.Equal("moved", await RunAsync(PhoneFiles.MoveCommand(source, target)));
        await File.WriteAllTextAsync(source, "otro", Cancellation);
        Assert.Equal("exists", await RunAsync(PhoneFiles.MoveCommand(source, target)));

        Assert.Equal("nuevo", await File.ReadAllTextAsync(target, Cancellation));
        Assert.Equal(2, Directory.GetFiles(folder).Length);
        Directory.Delete(folder, recursive: true);

        async Task<string> RunAsync(string command)
        {
            using Process shell = Process.Start(
                new ProcessStartInfo("/bin/sh", ["-c", command]) { RedirectStandardOutput = true, WorkingDirectory = folder })!;
            return (await shell.StandardOutput.ReadToEndAsync(Cancellation)).Trim();
        }
    }

    private sealed class LastValue : IProgress<long>
    {
        public long Value { get; private set; }

        public void Report(long value) => Value = value;
    }

    private sealed class Callback(Action<long> action) : IProgress<long>
    {
        public void Report(long value) => action(value);
    }
}
