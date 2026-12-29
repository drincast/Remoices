namespace RemoteDevices.Agent.Core;

/// <summary>
/// Aviso en la pantalla del PC controlado mientras alguien está conectado, con un botón para cortar. Si no se puede
/// mostrar, nadie entra.
/// </summary>
public interface IConnectionNotice
{
    /// <summary>Muestra el aviso y espera a que esté en pantalla. Se llama desde cualquier hilo.</summary>
    /// <returns>Si la persona de este PC puede verlo.</returns>
    bool Show(string peerName);

    void Hide();
}
