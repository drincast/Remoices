using System.Reflection;

namespace RemoteDevices.Core;

/// <summary>
/// Nombre y versión de la app, leídos del ensamblado. El nombre se define en un solo sitio:
/// <c>ProductName</c> en Directory.Build.props.
/// </summary>
public static class ProductInfo
{
    private static readonly Assembly Assembly = typeof(ProductInfo).Assembly;

    public static string Name { get; } =
        Assembly.GetCustomAttribute<AssemblyProductAttribute>()?.Product ?? "App";

    public static string Version { get; } =
        Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
}
