namespace RemoteDevices.Core.Platform;

/// <summary>Carpetas de la app para el usuario actual, en Windows y Linux.</summary>
public sealed class AppPaths
{
    public AppPaths(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        Root = root;
    }

    public string Root { get; }

    public string Logs => Path.Combine(Root, "logs");

    /// <summary>Herramientas que el usuario pidió descargar, como adb.</summary>
    public string Tools => Path.Combine(Root, "tools");

    /// <summary>Calidad de video que eligió la persona.</summary>
    public string VideoQuality => Path.Combine(Root, "video.json");

    /// <summary>Lo que se comparte entre el móvil y el PC.</summary>
    public string Preferences => Path.Combine(Root, "preferences.json");

    /// <summary>Clave con la que este PC se presenta a los que maneja.</summary>
    public string Identity => Path.Combine(Root, "identity.key");

    /// <summary>PC que se pueden manejar desde este.</summary>
    public string PairedPcs => Path.Combine(Root, "pcs.json");

    /// <summary>
    /// Windows: %LOCALAPPDATA%\RemoteDevices. Linux: ~/.local/share/RemoteDevices (o XDG_DATA_HOME).
    /// </summary>
    public static AppPaths ForCurrentUser()
    {
        string baseFolder = Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData,
            Environment.SpecialFolderOption.DoNotVerify);
        return new AppPaths(Path.Combine(baseFolder, ProductInfo.Name));
    }
}
