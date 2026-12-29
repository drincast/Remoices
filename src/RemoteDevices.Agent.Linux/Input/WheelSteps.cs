using RemoteDevices.Link.Messages.Input;

namespace RemoteDevices.Agent.Linux.Input;

/// <summary>Junta partes de un paso de la rueda, que mandan los paneles táctiles, hasta completar uno.</summary>
internal struct WheelSteps
{
    private int _turned;

    public int Add(int more)
    {
        _turned += more;
        int steps = _turned / PointerWheel.Step;
        _turned -= steps * PointerWheel.Step;
        return steps;
    }
}
