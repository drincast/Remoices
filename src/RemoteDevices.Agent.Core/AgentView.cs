namespace RemoteDevices.Agent.Core;

/// <summary>Todo lo que enseña la ventana del agente, ya en palabras. La ventana solo lo coloca.</summary>
public sealed record AgentView
{
    public required string Machine { get; init; }

    public required string Status { get; init; }

    /// <summary>El archivo que va o viene, o el último, o nada.</summary>
    public required string Files { get; init; }

    /// <summary>Código en grande, o nada si no se está emparejando.</summary>
    public required string Code { get; init; }

    public required string PairingHelp { get; init; }

    public required string PairingButton { get; init; }

    public required IReadOnlyList<PeerRow> Peers { get; init; }

    public required IReadOnlyList<string> History { get; init; }

    /// <summary>Algo que la persona debe saber, o nada.</summary>
    public required string Problem { get; init; }

    public bool Equals(AgentView? other) =>
        other is not null && Machine == other.Machine && Status == other.Status && Files == other.Files && Code == other.Code
        && PairingHelp == other.PairingHelp && PairingButton == other.PairingButton && Problem == other.Problem
        && Peers.SequenceEqual(other.Peers) && History.SequenceEqual(other.History);

    public override int GetHashCode() => HashCode.Combine(Machine, Status, Files, PairingHelp, Problem, Peers.Count, History.Count);

    // El código está en pantalla y no debe acabar en ningún otro sitio.
    public override string ToString() => $"{nameof(AgentView)} ({Status})";
}

/// <param name="Id">Huella del PC, para olvidarlo.</param>
/// <param name="Text">Lo que se lee en la lista.</param>
public sealed record PeerRow(string Id, string Text);
