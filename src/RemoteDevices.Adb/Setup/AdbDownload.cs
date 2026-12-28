using System.Runtime.InteropServices;

namespace RemoteDevices.Adb.Setup;

/// <summary>
/// De dónde baja la app su copia de adb: el paquete oficial de Google, en una versión fija y con su SHA-256.
/// La versión y las sumas son las que fija scrcpy 5.1 en app/deps/adb_windows.sh y adb_linux.sh.
/// </summary>
public sealed record AdbDownload(Uri Address, string Sha256)
{
    public const string Version = "37.0.4";

    /// <summary>Página de Google con los términos del paquete.</summary>
    public static Uri TermsPage { get; } = new("https://developer.android.com/tools/releases/platform-tools");

    /// <summary>Nulo si Google no publica adb para este sistema (por ejemplo, Linux en ARM).</summary>
    public static AdbDownload? ForThisSystem()
    {
        if (OperatingSystem.IsWindows())
        {
            return Create("win", "03970b47fa3fa4115287c1ed1a47226bbee4d7af467abf42b31ddcdbac02722a");
        }

        return OperatingSystem.IsLinux() && RuntimeInformation.OSArchitecture == Architecture.X64
            ? Create("linux", "dc3b78d8707b2163a510bc6a4715315e7735df71282d5112544fceeb96ad9ec8")
            : null;
    }

    private static AdbDownload Create(string system, string sha256) =>
        new(new Uri($"https://dl.google.com/android/repository/platform-tools_r{Version}-{system}.zip"), sha256);
}
