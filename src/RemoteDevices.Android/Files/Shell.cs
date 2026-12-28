namespace RemoteDevices.Android.Files;

internal static class Shell
{
    /// <summary>Entre comillas simples el móvil no interpreta nada, así que ningún nombre puede ejecutar órdenes.</summary>
    public static string Quote(string text) => $"'{text.Replace("'", "'\\''", StringComparison.Ordinal)}'";
}
