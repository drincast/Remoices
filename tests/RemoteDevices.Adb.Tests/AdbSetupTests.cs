using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using Microsoft.Extensions.Logging.Abstractions;
using RemoteDevices.Adb.Setup;
using RemoteDevices.Simulation;

namespace RemoteDevices.Adb.Tests;

public sealed class AdbSetupTests : IDisposable
{
    private static readonly Uri Address = new("https://example.test/platform-tools.zip");
    private readonly string _folder = Directory.CreateTempSubdirectory("rd-adb-").FullName;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Prefers_the_copy_downloaded_by_the_app()
    {
        string own = CreateAdb(Path.Combine(_folder, "tools", "platform-tools"));
        string sdk = Path.Combine(_folder, "sdk");
        CreateAdb(Path.Combine(sdk, "platform-tools"));

        Assert.Equal(own, Locator(("ANDROID_HOME", sdk)).Find());
    }

    [Fact]
    public void Finds_adb_in_the_path()
    {
        string adb = CreateAdb(Path.Combine(_folder, "bin"));

        Assert.Equal(adb, Locator(("PATH", $"{Path.Combine(_folder, "otra")}{Path.PathSeparator}{Path.Combine(_folder, "bin")}")).Find());
    }

    [Fact]
    public void Returns_nothing_when_adb_is_not_installed() => Assert.Null(Locator().Find());

    [Fact]
    public async Task Fails_clearly_when_there_is_no_server_and_no_adb()
    {
        await using var server = new FakeAdbServer();
        var endpoint = new AdbEndpoint("127.0.0.1", server.Port);
        await server.DisposeAsync();
        var starter = new AdbServerStarter(new AdbClient(endpoint), Locator(), endpoint, NullLogger.Instance);

        await Assert.ThrowsAsync<AdbNotFoundException>(() => starter.EnsureStartedAsync(Cancellation));
    }

    [Fact]
    public async Task Uses_a_server_that_is_already_running()
    {
        await using var server = new FakeAdbServer();
        var endpoint = new AdbEndpoint("127.0.0.1", server.Port);
        var starter = new AdbServerStarter(new AdbClient(endpoint), Locator(), endpoint, NullLogger.Instance);

        await starter.EnsureStartedAsync(Cancellation);
    }

    [Fact]
    public async Task Installs_a_package_with_the_expected_hash()
    {
        byte[] package = CreatePackage();
        string tools = Path.Combine(_folder, "tools");
        using var http = new HttpClient(new StubHandler(package));

        await new AdbInstaller(http, new AdbDownload(Address, Hash(package)), tools).InstallAsync(Cancellation);

        Assert.Equal(Path.Combine(tools, "platform-tools", AdbLocator.FileName), Locator().Find());
        Assert.Single(Directory.GetFileSystemEntries(tools));
    }

    [Fact]
    public async Task Rejects_a_package_with_another_hash()
    {
        using var http = new HttpClient(new StubHandler(CreatePackage()));
        var installer = new AdbInstaller(http, new AdbDownload(Address, Hash([1])), Path.Combine(_folder, "tools"));

        await Assert.ThrowsAsync<AdbException>(() => installer.InstallAsync(Cancellation));

        Assert.Null(Locator().Find());
    }

    private static string Hash(byte[] content) => Convert.ToHexStringLower(SHA256.HashData(content));

    private static byte[] CreatePackage()
    {
        var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create))
        {
            using Stream entry = archive.CreateEntry("platform-tools/" + AdbLocator.FileName).Open();
            entry.Write("falso"u8);
        }

        return memory.ToArray();
    }

    private static string CreateAdb(string folder)
    {
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, AdbLocator.FileName);
        File.WriteAllText(file, "falso");
        return file;
    }

    private AdbLocator Locator(params (string Name, string Value)[] variables) =>
        new(Path.Combine(_folder, "tools"), name => variables.FirstOrDefault(v => v.Name == name).Value);

    private sealed class StubHandler(byte[] content) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(content) });
    }
}
