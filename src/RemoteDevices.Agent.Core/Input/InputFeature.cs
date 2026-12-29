using System.Diagnostics;
using Microsoft.Extensions.Logging;
using RemoteDevices.Link.Messages;
using RemoteDevices.Link.Messages.Input;
using RemoteDevices.Link.Transport;

namespace RemoteDevices.Agent.Core.Input;

/// <summary>
/// Pasa a este PC el ratón y el teclado del visor. Sabe qué está pulsado y lo suelta todo al terminar: una conexión que se
/// corta no puede dejar un botón o una tecla apretados. Nunca registra qué se pulsa ni qué se escribe.
/// </summary>
public sealed class InputFeature : IAgentFeature
{
    // Una mano no pasa de aquí. Sin límite, un visor mal hecho podría hacer crecer la lista.
    private const int MostKeys = 16;

    private static readonly TimeSpan CheckEvery = TimeSpan.FromMilliseconds(400);

    // Más que lo que tarda cualquier teclado en empezar a repetir una tecla que sigue apretada.
    private static readonly TimeSpan SilenceLimit = TimeSpan.FromSeconds(1.5);

    private static readonly (HeldKeys Held, RemoteKey Key)[] Holding =
    [
        (HeldKeys.Control, RemoteKey.ControlLeft),
        (HeldKeys.Shift, RemoteKey.ShiftLeft),
        (HeldKeys.Alt, RemoteKey.AltLeft),
        (HeldKeys.Meta, RemoteKey.MetaLeft),
    ];

    private readonly LinkSession _session;
    private readonly IInputDevice _device;
    private readonly ILogger _log;
    private readonly Lock _gate = new();
    private readonly List<(RemoteKey Key, char Character)> _keys = [];
    private readonly HashSet<PointerButton> _buttons = [];
    private readonly TimeSpan _silenceLimit;
    private readonly Timer _silence;
    private InputState _state = InputState.Ready;
    private long _checked;
    private bool _disposed;

    /// <param name="session">Conexión con el visor.</param>
    /// <param name="device">Ratón y teclado de este PC. Los cierra al terminar.</param>
    /// <param name="log">Registro.</param>
    /// <param name="silenceLimit">Cuánto se deja una tecla apretada sin noticias del visor.</param>
    public InputFeature(LinkSession session, IInputDevice device, ILogger log, TimeSpan? silenceLimit = null)
    {
        (_session, _device, _log) = (session, device, log);
        _silenceLimit = silenceLimit ?? SilenceLimit;
        _silence = new Timer(_ => ReleaseForgotten());
        Check();
    }

    public bool Handle(Message message)
    {
        switch (message.Type)
        {
            case MessageType.PointerMove:
                PointerMove move = PointerMove.Read(message);
                Do(() =>
                {
                    Hold(move.Held);
                    _device.Move(move.Place);
                });
                return true;
            case MessageType.PointerButton:
                PointerButtonChange button = PointerButtonChange.Read(message);
                Do(() => Press(button));
                return true;
            case MessageType.PointerWheel:
                PointerWheel wheel = PointerWheel.Read(message);
                Do(() =>
                {
                    Hold(wheel.Held);
                    _device.Move(wheel.Place);
                    _device.Turn(wheel.Right, wheel.Up);
                });
                return true;
            case MessageType.Key:
                KeyChange key = KeyChange.Read(message);
                if (!key.Key.IsPhoneButton())
                {
                    Do(() => Press(key));
                }

                return true;
            case MessageType.Text:
                TypedText typed = TypedText.Read(message);
                Do(() =>
                {
                    // Con Ctrl apretado, una letra sería una orden y no texto.
                    Hold(HeldKeys.None);
                    _device.Type(typed.Text);
                });
                return true;
            case MessageType.InputRelease:
                message.Read().End();
                Do(ReleaseAll);
                return true;
            default:
                return false;
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (!_disposed)
            {
                Try(ReleaseAll);
                _disposed = true;
                _silence.Dispose();
                _device.Dispose();
            }
        }
    }

    private void Do(Action action)
    {
        lock (_gate)
        {
            if (!_disposed)
            {
                Try(action);
                Check();
                _silence.Change(_keys.Exists(IsRepeated) ? _silenceLimit : Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            }
        }
    }

    /// <summary>
    /// El visor repite una tecla mientras siga apretada. Si calla, la red se paró, y hay sistemas que repiten solos: un Supr
    /// olvidado borraría un documento entero antes de dar la conexión por perdida.
    /// </summary>
    private void ReleaseForgotten()
    {
        lock (_gate)
        {
            if (!_disposed)
            {
                Try(() => Release(IsRepeated));
            }
        }
    }

    private static bool IsRepeated((RemoteKey Key, char Character) entry) => entry.Key.Holds() == HeldKeys.None;

    private void Try(Action action)
    {
        try
        {
            action();
        }
        catch (InputRefusedException error)
        {
            Report(InputState.Refused, error);
        }
    }

    private void Press(PointerButtonChange change)
    {
        Hold(change.Held);
        _device.Move(change.Place);
        if (change.IsDown ? _buttons.Add(change.Button) : _buttons.Remove(change.Button))
        {
            _device.Press(change.Button, change.IsDown);
        }
    }

    private void Press(KeyChange change)
    {
        // Las teclas que se mantienen se ajustan primero, menos la que justo se está pulsando o soltando.
        HeldKeys own = change.Key.Holds();
        Hold((change.Held & ~own) | (own & Pressed()));
        (RemoteKey Key, char Character) key = (change.Key, change.Character);
        if (change.IsDown)
        {
            if (_keys.Contains(key) || _keys.Count < MostKeys)
            {
                _keys.Remove(key);
                _keys.Add(key);
                Send(key, isDown: true);
            }
        }
        else if (_keys.Remove(key))
        {
            Send(key, isDown: false);
        }
    }

    /// <summary>Deja mantenidas esas teclas y ninguna más. Así se corrige sola una que se soltó sin que el visor lo viera.</summary>
    private void Hold(HeldKeys wanted)
    {
        HeldKeys pressed = Pressed();
        if (wanted == pressed)
        {
            return;
        }

        foreach ((HeldKeys held, RemoteKey key) in Holding)
        {
            if (wanted.HasFlag(held) && !pressed.HasFlag(held))
            {
                _keys.Add((key, default));
                _device.Press(key, isDown: true);
            }
            else if (!wanted.HasFlag(held) && pressed.HasFlag(held))
            {
                Release(entry => entry.Key.Holds() == held);
            }
        }
    }

    private HeldKeys Pressed() => _keys.Aggregate(HeldKeys.None, (all, entry) => all | entry.Key.Holds());

    private void ReleaseAll()
    {
        // Los signos antes que Ctrl o Alt, en el orden en que los soltaría una mano.
        Release(IsRepeated);
        Release(_ => true);
        foreach (PointerButton button in _buttons.ToArray())
        {
            _buttons.Remove(button);
            _device.Press(button, isDown: false);
        }
    }

    private void Release(Predicate<(RemoteKey Key, char Character)> which)
    {
        foreach ((RemoteKey Key, char Character) key in _keys.FindAll(which))
        {
            _keys.Remove(key);
            Send(key, isDown: false);
        }
    }

    private void Send((RemoteKey Key, char Character) key, bool isDown)
    {
        if (key.Key == RemoteKey.Character)
        {
            _device.Press(key.Character, isDown);
        }
        else
        {
            _device.Press(key.Key, isDown);
        }
    }

    /// <summary>El sistema no siempre dice que ignoró algo, así que se le pregunta de vez en cuando.</summary>
    private void Check()
    {
        if (_checked == 0 || Stopwatch.GetElapsedTime(_checked) > CheckEvery)
        {
            _checked = Stopwatch.GetTimestamp();
            Report(_device.State, null);
        }
    }

    private void Report(InputState state, Exception? error)
    {
        if (_state != state)
        {
            _state = state;
            _session.Post(MessageType.InputState, new InputStateChanged(state).Write());
            _log.LogInformation(error, "Ratón y teclado: {State}", state);
        }
    }
}
