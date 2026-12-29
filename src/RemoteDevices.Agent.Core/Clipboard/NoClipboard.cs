using RemoteDevices.Link.Messages.Clipboard;

namespace RemoteDevices.Agent.Core.Clipboard;

/// <summary>Cuando este escritorio no deja usar su portapapeles.</summary>
public sealed class NoClipboard : IClipboardDevice
{
    public event Action<string>? Copied
    {
        add { }
        remove { }
    }

    public event Action? StateChanged
    {
        add { }
        remove { }
    }

    public ClipboardState State => ClipboardState.Unavailable;

    public void Watch(bool isOn)
    {
    }

    public void Write(string text)
    {
    }
}
