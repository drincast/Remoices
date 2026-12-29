using RemoteDevices.Link.Messages;
using RemoteDevices.Link.Transport;

namespace RemoteDevices.Agent.Core;

/// <summary>Una parte de lo que se puede hacer con la conexión abierta: imagen, control, portapapeles…</summary>
public interface IAgentFeature : IDisposable
{
    /// <summary>Atiende un mensaje si es suyo.</summary>
    /// <returns>Falso si no le toca.</returns>
    bool Handle(Message message);
}

/// <summary>Crea una de esas partes para una conexión. Se desecha al terminar.</summary>
public delegate IAgentFeature AgentFeatureFactory(LinkSession session);
