using RemoteDevices.Adb.Protocol;

namespace RemoteDevices.Adb.Tests;

public sealed class DeviceListParserTests
{
    [Fact]
    public void Reads_an_authorized_device()
    {
        AdbDevice device = Assert.Single(DeviceListParser.Parse(
            "R58M12ABCDE            device usb:1-2 product:a52qnsxx model:SM_A525F device:a52q transport_id:4\n"));

        Assert.Equal("R58M12ABCDE", device.Serial);
        Assert.Equal(AdbDeviceState.Online, device.State);
        Assert.Equal("SM A525F", device.Model);
        Assert.Equal("4", device.TransportId);
    }

    [Theory]
    [InlineData("unauthorized", AdbDeviceState.Unauthorized)]
    [InlineData("authorizing", AdbDeviceState.Unauthorized)]
    [InlineData("offline", AdbDeviceState.Offline)]
    [InlineData("recovery", AdbDeviceState.Other)]
    [InlineData("no permissions (missing udev rules? user is in the plugdev group); see [http://developer.android.com/tools/device.html]", AdbDeviceState.NoPermissions)]
    public void Reads_other_states(string text, AdbDeviceState expected)
    {
        AdbDevice device = Assert.Single(DeviceListParser.Parse($"ABC123 {text} usb:3-1 transport_id:1\n"));

        Assert.Equal(expected, device.State);
        Assert.Equal(text, device.RawState);
    }

    [Fact]
    public void Reads_a_device_without_serial_number()
    {
        AdbDevice device = Assert.Single(DeviceListParser.Parse("(no serial number)     no permissions; see [x] usb:3-1\n"));

        Assert.Equal("(no serial number)", device.Serial);
        Assert.Equal(AdbDeviceState.NoPermissions, device.State);
    }

    [Theory]
    [InlineData("")]
    [InlineData("\n\n")]
    [InlineData("basura")]
    public void Ignores_empty_or_broken_lines(string text) => Assert.Empty(DeviceListParser.Parse(text));
}
