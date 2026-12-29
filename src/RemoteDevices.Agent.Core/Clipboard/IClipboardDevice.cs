using RemoteDevices.Link.Messages.Clipboard;

namespace RemoteDevices.Agent.Core.Clipboard;

/// <summary>
/// El portapapeles de este PC. Solo texto. Mientras no se comparta, ni se mira. Es el mismo para todas las conexiones: lo que
/// puso una tiene que poder pegarse después de que se vaya.
/// </summary>
public interface IClipboardDevice
{
    /// <summary>Hay texto nuevo, tal como lo da el sistema. Llega de cualquier hilo, y también por lo que escribe el agente.</summary>
    event Action<string>? Copied;

    /// <summary>Cambió <see cref="State"/>.</summary>
    event Action? StateChanged;

    /// <summary>Si este escritorio deja usarlo.</summary>
    ClipboardState State { get; }

    /// <summary>Empieza o deja de avisar.</summary>
    void Watch(bool isOn);

    /// <summary>Pone un texto. No espera. Si llegan varios seguidos, vale el último.</summary>
    void Write(string text);
}
