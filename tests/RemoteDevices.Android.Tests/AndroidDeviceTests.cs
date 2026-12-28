using RemoteDevices.Adb;
using RemoteDevices.Android.Devices;

namespace RemoteDevices.Android.Tests;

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
}
