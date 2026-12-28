using System.Security.Cryptography;
using RemoteDevices.Simulation;

namespace RemoteDevices.Adb.Tests;

/// <summary>
/// Lo que la app espera de adb. Las mismas pruebas corren contra el servidor simulado y contra el adb
/// real; así se nota si el simulado se aparta de la realidad.
/// </summary>
public abstract class AdbClientContract
{
    protected static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    protected FakePhone Phone { get; } = new("SIMULADO01");

    protected abstract AdbClient Client { get; }

    /// <summary>Serie con la que adb ve al móvil simulado.</summary>
    protected abstract string Serial { get; }

    [Fact]
    public async Task Reports_the_server_version() =>
        Assert.True(await Client.GetServerVersionAsync(Cancellation) >= 41);

    [Fact]
    public async Task Runs_a_command_and_returns_its_output() =>
        Assert.Equal("33\n", await Client.ExecuteTextAsync(Serial, "getprop ro.build.version.sdk", Cancellation));

    [Fact]
    public async Task Fails_when_the_device_does_not_exist()
    {
        AdbException error = await Assert.ThrowsAsync<AdbException>(
            () => Client.ExecuteTextAsync("NO-EXISTE", "getprop x", Cancellation));

        Assert.Contains("not found", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(700_000)]
    public async Task Pushes_a_file_without_changing_it(int size)
    {
        byte[] content = RandomNumberGenerator.GetBytes(size);

        await Client.PushAsync(Serial, new MemoryStream(content), "/data/local/tmp/prueba.bin", Cancellation);

        Assert.Equal(content, Phone.Files["/data/local/tmp/prueba.bin"]);
    }

    [Fact]
    public async Task Explains_why_a_push_was_rejected()
    {
        AdbException error = await Assert.ThrowsAsync<AdbException>(
            () => Client.PushAsync(Serial, new MemoryStream([1]), "/system/prueba.bin", Cancellation));

        Assert.Contains("Permission denied", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Forwards_and_releases_a_local_port()
    {
        int port = await Client.ForwardAsync(Serial, "localabstract:prueba", Cancellation);
        Assert.InRange(port, 1, 65535);

        await Client.RemoveForwardAsync(Serial, port, Cancellation);

        await Assert.ThrowsAsync<AdbException>(() => Client.RemoveForwardAsync(Serial, port, Cancellation));
    }

    [Fact]
    public async Task Lists_the_device_and_reports_when_it_changes()
    {
        await using IAsyncEnumerator<IReadOnlyList<AdbDevice>> lists =
            Client.TrackDevicesAsync(Cancellation).GetAsyncEnumerator(Cancellation);

        AdbDevice device = await WaitForAsync(lists, AdbDeviceState.Online);
        Assert.Equal("Simulado 13", device.Model);

        await DisconnectAsync();
        do
        {
            Assert.True(await lists.MoveNextAsync());
        }
        while (lists.Current.Any(d => d.State == AdbDeviceState.Online));
    }

    protected abstract Task DisconnectAsync();

    protected async Task<AdbDevice> WaitForAsync(IAsyncEnumerator<IReadOnlyList<AdbDevice>> lists, AdbDeviceState state)
    {
        while (await lists.MoveNextAsync())
        {
            if (lists.Current.FirstOrDefault(d => d.Serial == Serial && d.State == state) is { } device)
            {
                return device;
            }
        }

        throw new InvalidOperationException("La lista terminó sin mostrar el dispositivo.");
    }
}
