using RemoteDevices.Adb.Protocol;
using RemoteDevices.Adb.Wireless;

namespace RemoteDevices.Adb.Tests;

public sealed class WirelessServiceTests
{
    [Fact]
    public void Reads_both_kinds_and_ignores_the_old_one()
    {
        IReadOnlyList<WirelessService> services = WirelessService.Parse(
            "adb-A-x1\t_adb-tls-pairing._tcp\t192.0.2.1:37001\n"
            + "adb-A-x1\t_adb-tls-connect._tcp.\t192.0.2.1:41001\n"
            + "adb-B\t_adb._tcp\t192.0.2.2:5555\n");

        Assert.Equal(
            [
                new WirelessService("adb-A-x1", WirelessServiceKind.Pairing, "192.0.2.1:37001"),
                new WirelessService("adb-A-x1", WirelessServiceKind.Connect, "192.0.2.1:41001"),
            ],
            services);
    }

    [Fact]
    public void Reads_a_wireless_serial_with_spaces()
    {
        AdbDevice device = Assert.Single(DeviceListParser.Parse(
            "adb-A-x1 (2)._adb-tls-connect._tcp device product:p model:Uno_13 device:d transport_id:3\n"));

        Assert.Equal("adb-A-x1 (2)._adb-tls-connect._tcp", device.Serial);
        Assert.Equal(AdbDeviceState.Online, device.State);
        Assert.Equal("Uno 13", device.Model);
    }
}
