namespace RemoteDevices.Agent.Core;

/// <summary>Lo que la persona puede pedir desde la ventana del agente.</summary>
public interface IAgentActions
{
    void TogglePairing();

    void Forget(string peerId);

    void Cut();

    /// <summary>Ofrece un archivo de este PC a quien está conectado.</summary>
    void SendFile(string path);
}

/// <summary>
/// Ventana del agente y aviso de conexión, hechos con lo que trae cada sistema para que el agente pese poco.
/// </summary>
public interface IAgentWindow : IConnectionNotice, IDisposable
{
    /// <summary>Cambia lo que se ve. Se llama desde cualquier hilo.</summary>
    void Update(AgentView view);

    /// <summary>Atiende la ventana hasta que la persona la cierra.</summary>
    void Run(IAgentActions actions);

    /// <summary>Cierra la ventana. Se llama desde cualquier hilo.</summary>
    void Close();
}
