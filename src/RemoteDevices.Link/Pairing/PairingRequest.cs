using RemoteDevices.Link.Identity;
using RemoteDevices.Link.Messages;
using RemoteDevices.Link.Transport;

namespace RemoteDevices.Link.Pairing;

/// <summary>Lado del visor: pide emparejarse con el código que la persona leyó en el otro PC.</summary>
public static class PairingRequest
{
    /// <returns>Nombre del otro PC. Al volver, los dos demostraron tener el mismo código.</returns>
    /// <exception cref="LinkException">El código no coincide, o el otro PC no está mostrando uno.</exception>
    public static string Send(MessagePipe pipe, MachineIdentity me, string myName, string code)
    {
        ArgumentNullException.ThrowIfNull(pipe);
        ArgumentNullException.ThrowIfNull(me);
        pipe.Write(MessageType.Hello, new Hello(HelloIntent.Pair, myName).Write().Span);
        pipe.Expect(MessageType.Welcome);
        PairingExchange.AsViewer(pipe, code, me.Id);
        return Welcome.Read(pipe.Expect(MessageType.Welcome)).Name;
    }
}
