using System.Globalization;
using RemoteDevices.Adb;

namespace RemoteDevices.Android.Devices;

/// <summary>Lee marca, modelo y versión de un móvil conectado.</summary>
public sealed class DevicePropertiesReader(IAdbClient adb)
{
    private const string Command =
        "getprop ro.product.manufacturer; getprop ro.product.model; getprop ro.build.version.release; getprop ro.build.version.sdk";

    public async Task<AndroidDevice> ReadAsync(AdbDevice device, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(device);
        string output = await adb.ExecuteTextAsync(device.Serial, Command, cancellation).ConfigureAwait(false);
        string[] lines = output.Split('\n', StringSplitOptions.TrimEntries);
        return new AndroidDevice(device.Serial, device.State)
        {
            Manufacturer = Capitalize(LineAt(lines, 0)),
            Model = LineAt(lines, 1) ?? device.Model,
            AndroidVersion = LineAt(lines, 2),
            ApiLevel = int.TryParse(LineAt(lines, 3), CultureInfo.InvariantCulture, out int api) ? api : null,
        };
    }

    private static string? LineAt(string[] lines, int index) =>
        index < lines.Length && lines[index].Length > 0 ? lines[index] : null;

    // Android suele dar la marca en minúscula ("samsung").
    private static string? Capitalize(string? text) =>
        text is null ? null : char.ToUpperInvariant(text[0]) + text[1..];
}
