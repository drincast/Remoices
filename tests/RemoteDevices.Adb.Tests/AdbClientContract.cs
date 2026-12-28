using System.Security.Cryptography;
using RemoteDevices.Adb.Wireless;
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

    protected abstract AdbWireless Wireless { get; }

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
    public async Task Sends_input_to_a_command_and_reads_its_answer()
    {
        byte[] content = RandomNumberGenerator.GetBytes(700_000);
        await using Stream connection = await Client.ExecuteAsync(Serial, "cmd package install -r -S 700000", Cancellation);

        await connection.WriteAsync(content, Cancellation);

        Assert.Equal("Success\n", await new StreamReader(connection).ReadToEndAsync(Cancellation));
        Assert.Equal(content, Assert.Single(Phone.InstalledApps));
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

    [Fact]
    public async Task Explains_a_wireless_phone_that_does_not_answer()
    {
        WirelessException pairing = await Assert.ThrowsAsync<WirelessException>(
            () => Wireless.PairAsync("127.0.0.1:1", "123456", Cancellation));
        WirelessException connecting = await Assert.ThrowsAsync<WirelessException>(
            () => Wireless.ConnectAsync("127.0.0.1:1", Cancellation));

        Assert.Equal(WirelessProblem.Unreachable, pairing.Problem);
        Assert.Equal(WirelessProblem.Unreachable, connecting.Problem);
    }

    [Fact]
    public async Task Connects_and_disconnects_by_address()
    {
        Assert.Empty(await Wireless.FindAsync(Cancellation));
        string address = await PrepareWirelessAsync();
        await using IAsyncEnumerator<IReadOnlyList<AdbDevice>> lists =
            Client.TrackDevicesAsync(Cancellation).GetAsyncEnumerator(Cancellation);

        await Wireless.ConnectAsync(address, Cancellation);
        await Wireless.ConnectAsync(address, Cancellation);
        do
        {
            Assert.True(await lists.MoveNextAsync());
        }
        while (!lists.Current.Any(d => d.Serial == address && d.State == AdbDeviceState.Online));

        await Wireless.DisconnectAsync(address, Cancellation);
        while (lists.Current.Any(d => d.Serial == address))
        {
            Assert.True(await lists.MoveNextAsync());
        }

        await Assert.ThrowsAsync<AdbException>(() => Wireless.DisconnectAsync(address, Cancellation));
    }

    /// <summary>Deja en la red un móvil listo para conectarse y devuelve su dirección.</summary>
    protected abstract Task<string> PrepareWirelessAsync();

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
