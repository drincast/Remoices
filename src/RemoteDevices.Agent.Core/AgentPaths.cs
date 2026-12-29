namespace RemoteDevices.Agent.Core;

/// <summary>Archivos del agente. Van aparte de los del visor: un PC puede usar los dos.</summary>
public sealed record AgentPaths(string Identity, string Peers, string History, string Logs)
{
    public static AgentPaths In(string root)
    {
        string folder = Path.Combine(root, "agent");
        return new AgentPaths(
            Path.Combine(folder, "identity.key"),
            Path.Combine(folder, "paired.json"),
            Path.Combine(folder, "history.jsonl"),
            Path.Combine(folder, "logs"));
    }
}
