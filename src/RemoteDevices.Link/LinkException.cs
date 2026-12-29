namespace RemoteDevices.Link;

/// <summary>Por qué no se pudo conectar o emparejar con el otro PC.</summary>
public enum LinkProblem
{
    /// <summary>No responde nadie en esa dirección, o la red se cortó.</summary>
    Unreachable,

    /// <summary>Lo que hay al otro lado no habla este protocolo o mandó algo mal formado.</summary>
    Protocol,

    /// <summary>Los dos programas son de versiones que no se entienden.</summary>
    Version,

    /// <summary>El otro PC no reconoce a este: hay que emparejarlos.</summary>
    NotPaired,

    /// <summary>El otro PC no es el que se emparejó, aunque responda en la misma dirección.</summary>
    WrongMachine,

    /// <summary>El otro PC no está mostrando un código.</summary>
    PairingClosed,

    /// <summary>El código no es el que muestra el otro PC.</summary>
    WrongCode,

    /// <summary>El otro PC ya atiende a alguien.</summary>
    Busy,

    /// <summary>El otro PC no pudo mostrar su aviso y por eso no deja entrar.</summary>
    NoNotice,

    /// <summary>El otro PC cortó la conexión.</summary>
    Closed,
}

public sealed class LinkException : Exception
{
    public LinkException(LinkProblem problem, string message, Exception? inner = null)
        : base(message, inner) => Problem = problem;

    public LinkProblem Problem { get; }
}
