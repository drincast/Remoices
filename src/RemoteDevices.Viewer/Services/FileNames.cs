using System.Globalization;
using RemoteDevices.Core;

namespace RemoteDevices.Viewer.Services;

internal static class FileNames
{
    /// <summary>Un nombre con el móvil y la hora, solo con caracteres válidos en Windows y Linux.</summary>
    public static string For(string deviceName, DateTimeOffset time, string extension)
    {
        string safe = string.Concat(deviceName.Select(c => char.IsLetterOrDigit(c) ? c : '-'));
        return string.Create(CultureInfo.InvariantCulture, $"{ProductInfo.Name}_{safe}_{time:yyyyMMdd-HHmmss}.{extension}");
    }
}
