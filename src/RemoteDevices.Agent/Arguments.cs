using System.Globalization;
using RemoteDevices.Link.Transport;

namespace RemoteDevices.Agent;

/// <summary>Lo que se puede cambiar al abrir el agente. Nada de esto hace falta para usarlo.</summary>
/// <param name="Port">Puerto en el que escucha.</param>
/// <param name="Folder">Carpeta de datos, si no es la normal.</param>
internal sealed record Arguments(int Port, string? Folder)
{
    public const string Usage = "Uso: RemoteDevices.Agent [--port número] [--data carpeta]";

    /// <summary>Nada si hay algo que no se entiende: es mejor no abrir que abrir otra cosa.</summary>
    public static Arguments? Parse(string[] args)
    {
        var result = new Arguments(LinkPort.Default, null);
        for (int index = 0; index < args.Length; index += 2)
        {
            string? value = index + 1 < args.Length ? args[index + 1] : null;
            switch (args[index])
            {
                case "--port" when int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int port) && port is > 0 and <= 65535:
                    result = result with { Port = port };
                    break;
                case "--data" when !string.IsNullOrWhiteSpace(value):
                    result = result with { Folder = value };
                    break;
                default:
                    return null;
            }
        }

        return result;
    }
}
