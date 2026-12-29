using RemoteDevices.Link.Messages;
using RemoteDevices.Link.Messages.Clipboard;
using RemoteDevices.Link.Transport;

namespace RemoteDevices.Pc;

/// <summary>El portapapeles del otro PC. Hasta que se comparte, allí no se mira ni se toca.</summary>
public sealed class PcSharedClipboard
{
    private readonly LinkSession _link;
    private volatile bool _isShared;

    internal PcSharedClipboard(LinkSession link) => _link = link;

    /// <summary>Allí se copió un texto. Llega en el hilo que lee la red.</summary>
    public event Action<ClipboardText>? Copied;

    /// <summary>Cómo va allí. También en el hilo que lee la red.</summary>
    public event Action<ClipboardState>? StateChanged;

    public void Share(bool isOn)
    {
        _isShared = isOn;
        _link.Post(MessageType.ClipboardShare, new ClipboardShare(isOn).Write());
    }

    /// <summary>Lo deja copiado allí. Termina cuando ya salió de aquí, o se cortó la conexión.</summary>
    public Task WriteAsync(ClipboardText text)
    {
        ArgumentNullException.ThrowIfNull(text);

        // Detrás de todo lo demás: un texto largo no puede frenar el ratón.
        return _link.SendAsync(MessageType.ClipboardText, text.Write(), default, SendPriority.Bulk)
            .ContinueWith(static sent => _ = sent.Exception, TaskScheduler.Default);
    }

    internal bool Handle(Message message)
    {
        switch (message.Type)
        {
            case MessageType.ClipboardText:
                var text = ClipboardText.Read(message);
                if (_isShared)
                {
                    Copied?.Invoke(text);
                }

                return true;
            case MessageType.ClipboardState:
                ClipboardState state = ClipboardStateChanged.Read(message).State;
                if (_isShared)
                {
                    StateChanged?.Invoke(state);
                }

                return true;
            default:
                return false;
        }
    }
}
