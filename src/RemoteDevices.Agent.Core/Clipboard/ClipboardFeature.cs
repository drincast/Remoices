using Microsoft.Extensions.Logging;
using RemoteDevices.Link.Messages;
using RemoteDevices.Link.Messages.Clipboard;
using RemoteDevices.Link.Transport;

namespace RemoteDevices.Agent.Core.Clipboard;

/// <summary>
/// Lleva al visor lo que se copia en este PC, y al revés, solo mientras el visor lo pida. Lo que había copiado antes se queda
/// aquí. Nunca registra el texto, ni siquiera cuánto mide: ahí van contraseñas.
/// </summary>
public sealed class ClipboardFeature : IAgentFeature
{
    private readonly LinkSession _session;
    private readonly IClipboardDevice _device;
    private readonly ILogger _log;
    private readonly Lock _gate = new();
    private bool _isOn;
    private ClipboardText? _last;
    private ClipboardState? _told;

    /// <param name="session">Conexión con el visor.</param>
    /// <param name="device">Portapapeles de este PC.</param>
    /// <param name="log">Registro.</param>
    public ClipboardFeature(LinkSession session, IClipboardDevice device, ILogger log)
    {
        ArgumentNullException.ThrowIfNull(device);
        (_session, _device, _log) = (session, device, log);
        device.Copied += OnCopied;
        device.StateChanged += TellState;
    }

    public bool Handle(Message message)
    {
        switch (message.Type)
        {
            case MessageType.ClipboardShare:
                Share(ClipboardShare.Read(message).IsOn);
                return true;
            case MessageType.ClipboardText:
                Write(ClipboardText.Read(message));
                return true;
            default:
                return false;
        }
    }

    public void Dispose()
    {
        _device.Copied -= OnCopied;
        _device.StateChanged -= TellState;
        Share(false);
    }

    private void Share(bool isOn)
    {
        lock (_gate)
        {
            if (_isOn == isOn)
            {
                return;
            }

            _isOn = isOn;
            _last = null;
            _told = null;
        }

        _device.Watch(isOn);
        _log.LogInformation("Portapapeles compartido: {IsOn}", isOn);
        TellState();
    }

    private void Write(ClipboardText text)
    {
        lock (_gate)
        {
            // Puede venir de camino uno de justo antes de apagarlo.
            if (!_isOn)
            {
                return;
            }

            _last = text;
        }

        _device.Write(text.Text);
    }

    private void OnCopied(string raw)
    {
        ClipboardText? text = ClipboardText.From(raw);
        lock (_gate)
        {
            // Lo que se acaba de poner desde el visor también vuelve como si alguien lo hubiera copiado aquí.
            if (!_isOn || text is { Text: "" } || (text is not null && text == _last))
            {
                return;
            }

            _last = text;
        }

        if (text is null)
        {
            _session.Post(MessageType.ClipboardState, new ClipboardStateChanged(ClipboardState.TooLong).Write());
            return;
        }

        // Un texto largo no puede ponerse delante de la imagen ni del ratón.
        _ = _session.SendAsync(MessageType.ClipboardText, text.Write(), default, SendPriority.Bulk)
            .ContinueWith(static sent => _ = sent.Exception, TaskScheduler.Default);
    }

    private void TellState()
    {
        ClipboardState state = _device.State;
        lock (_gate)
        {
            if (!_isOn || _told == state)
            {
                return;
            }

            _told = state;
        }

        _session.Post(MessageType.ClipboardState, new ClipboardStateChanged(state).Write());
    }
}
