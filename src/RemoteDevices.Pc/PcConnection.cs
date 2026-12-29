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
        Screen = new PcScreen(link);
        Input = new PcInput(link, () => Screen.Current);
    }

    public PcScreen Screen { get; }

    public PcInput Input { get; }

    public string Name { get; }

    /// <summary>Termina con el motivo cuando cualquiera de los dos lados corta.</summary>
    public Task<LinkException> Ended => _link.Ended;

    /// <summary>Tiempo de ida y vuelta de la red.</summary>
    public TimeSpan? RoundTrip => _link.RoundTrip;

    internal LinkSession Link => _link;

    /// <summary>Empieza a recibir. Antes hay que apuntarse a los avisos que interesen, para no perder los primeros.</summary>
    public void Start() => _link.Start(Receive);

    public void Dispose()
    {
        _link.Close();
        _link.Dispose();
    }

    private void Receive(Message message)
    {
        if (!Screen.Handle(message) && !Input.Handle(message))
        {
            throw new LinkException(LinkProblem.Protocol, $"Mensaje desconocido: {message.Type}.");
        }
    }
}
