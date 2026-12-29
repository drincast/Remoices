namespace RemoteDevices.Agent.Core;

/// <summary>Archivos del agente. Van aparte de los del visor: un PC puede usar los dos.</summary>
/// <param name="Identity">La clave de este PC.</param>
/// <param name="Peers">Los PC que pueden entrar.</param>
/// <param name="History">Quién se conectó y cuándo.</param>
/// <param name="Permission">Permiso que un escritorio Wayland deja recordar para no volver a preguntar.</param>
/// <param name="Logs">Carpeta del registro.</param>
public sealed record AgentPaths(string Identity, string Peers, string History, string Permission, string Logs)
{
    public static AgentPaths In(string root)
    {
        string folder = Path.Combine(root, "agent");
        return new AgentPaths(
            Path.Combine(folder, "identity.key"),
            Path.Combine(folder, "paired.json"),
            Path.Combine(folder, "history.jsonl"),
            Path.Combine(folder, "permission"),
            Path.Combine(folder, "logs"));
    }
}
