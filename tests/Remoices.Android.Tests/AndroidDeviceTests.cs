using Remoices.Adb;
using Remoices.Android.Devices;

namespace Remoices.Android.Tests;

public sealed class AndroidDeviceTests
{
    [Theory]
    [InlineData("Samsung", "SM-A525F", "Samsung SM-A525F")]
    [InlineData("Huawei", "HUAWEI P30", "HUAWEI P30")]
    [InlineData(null, "Pixel 7", "Pixel 7")]
    [InlineData(null, null, "A1")]
    public void Builds_a_readable_name(string? manufacturer, string? model, string expected)
    {
        var device = new AndroidDevice("A1", AdbDeviceState.Online) { Manufacturer = manufacturer, Model = model };

        Assert.Equal(expected, device.DisplayName);
    }

    [Theory]
    [InlineData("emulator-5554", 5555)]
    [InlineData("emulator-5562", 5563)]
    [InlineData("emulator-", null)]
    [InlineData("emulator-x", null)]
    [InlineData("127.0.0.1:5563", null)]
    [InlineData("A1", null)]
    public void Knows_the_port_of_an_emulator(string serial, int? port)
    {
        Assert.Equal(port, new AndroidDevice(serial, AdbDeviceState.Offline).EmulatorPort);
        Assert.Equal(port is not null, new AndroidDevice(serial, AdbDeviceState.Offline).IsSilentEmulator);
        Assert.False(new AndroidDevice(serial, AdbDeviceState.Online).IsSilentEmulator);
    }
}
