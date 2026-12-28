namespace RemoteDevices.Adb.Wireless;

public enum WirelessProblem
{
    /// <summary>Nadie contesta en esa dirección.</summary>
    Unreachable,

    WrongCode,

    /// <summary>El móvil no reconoce a este PC.</summary>
    NotPaired,

    Other,
}

/// <summary>adb no pudo emparejar o conectar por Wi-Fi.</summary>
public sealed class WirelessException : AdbException
{
    public WirelessException()
    {
    }

    public WirelessException(string message)
        : base(message)
    {
    }

    public WirelessException(string message, Exception inner)
        : base(message, inner)
    {
    }

    public WirelessException(WirelessProblem problem, string message)
        : base(message) =>
        Problem = problem;

    public WirelessProblem Problem { get; } = WirelessProblem.Other;
}
