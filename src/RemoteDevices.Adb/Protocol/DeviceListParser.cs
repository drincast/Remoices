using RemoteDevices.Adb.Wireless;

namespace RemoteDevices.Adb.Protocol;

/// <summary>Lee la lista de "adb devices -l".</summary>
public static class DeviceListParser
{
    private const string MissingSerial = "(no serial number)";

    // Primera clave de los datos extra; lo que hay antes es el estado, que puede llevar espacios.
    private static readonly string[] ExtraKeys = ["usb:", "product:", "model:", "device:", "features:", "transport_id:"];

    public static IReadOnlyList<AdbDevice> Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return [.. text
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(ParseLine)
            .OfType<AdbDevice>()];
    }

    private static AdbDevice? ParseLine(string line)
    {
        int serialEnd = FindSerialEnd(line);
        if (serialEnd <= 0)
        {
            return null;
        }

        string serial = line[..serialEnd];
        string[] words = line[serialEnd..].Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
        string rawState = string.Join(' ', words.TakeWhile(word => !IsExtra(word)));
        return new AdbDevice(serial, ParseState(rawState), rawState)
        {
            Model = FindExtra(words, "model:")?.Replace('_', ' '),
            TransportId = FindExtra(words, "transport_id:"),
        };
    }

    private static int FindSerialEnd(string line)
    {
        if (line.StartsWith(MissingSerial, StringComparison.Ordinal))
        {
            return MissingSerial.Length;
        }

        // Por Wi-Fi la serie es el nombre del anuncio, que lleva espacios si está repetido: "adb-X (2)._adb-tls-connect._tcp".
        int type = line.IndexOf(WirelessService.ConnectType, StringComparison.Ordinal);
        return type > 0 ? type + WirelessService.ConnectType.Length : line.IndexOfAny([' ', '\t']);
    }

    private static bool IsExtra(string word) =>
        ExtraKeys.Any(key => word.StartsWith(key, StringComparison.Ordinal));

    private static string? FindExtra(string[] words, string key) =>
        words.FirstOrDefault(word => word.StartsWith(key, StringComparison.Ordinal))?[key.Length..];

    private static AdbDeviceState ParseState(string state) => state switch
    {
        "device" => AdbDeviceState.Online,
        "unauthorized" or "authorizing" => AdbDeviceState.Unauthorized,
        "offline" or "connecting" => AdbDeviceState.Offline,
        _ when state.StartsWith("no permissions", StringComparison.Ordinal) => AdbDeviceState.NoPermissions,
        _ => AdbDeviceState.Other,
    };
}
