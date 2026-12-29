using RemoteDevices.Link;
using RemoteDevices.Link.Messages;
using RemoteDevices.Link.Transport;

namespace RemoteDevices.Pc;

/// <summary>Conexión abierta con otro PC, vista desde el visor.</summary>
public sealed class PcConnection : IDisposable
{
    private readonly LinkSession _link;

    internal PcConnection(LinkSession link, string name)
    {
        _link = link;
        Name = name;
        link.Start(Receive);
    }

    public string Name { get; }

    /// <summary>Termina con el motivo cuando cualquiera de los dos lados corta.</summary>
    public Task<LinkException> Ended => _link.Ended;

    /// <summary>Tiempo de ida y vuelta de la red.</summary>
    public TimeSpan? RoundTrip => _link.RoundTrip;

    public void Dispose()
    {
        _link.Close();
        _link.Dispose();
    }

    private static void Receive(Message message) =>
        throw new LinkException(LinkProblem.Protocol, $"Mensaje desconocido: {message.Type}.");
}
