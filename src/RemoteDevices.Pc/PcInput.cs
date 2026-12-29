using System.Diagnostics;
using RemoteDevices.Link.Messages;
using RemoteDevices.Link.Messages.Input;
using RemoteDevices.Link.Transport;

namespace RemoteDevices.Pc;

/// <summary>El ratón y el teclado del otro PC, sobre la pantalla que se esté viendo.</summary>
public sealed class PcInput
{
    // Un ratón de juego avisa mil veces por segundo. El otro PC no necesita más de estas.
    private static readonly TimeSpan MoveEvery = TimeSpan.FromMilliseconds(8);

    private readonly LinkSession _link;
    private readonly Func<string> _screen;
    private readonly Lock _gate = new();
    private PointerMove? _waiting;
    private long _moved;

    internal PcInput(LinkSession link, Func<string> screen) => (_link, _screen) = (link, screen);

    /// <summary>El otro PC deja o no deja que lo manejen. Llega en el hilo que lee la red.</summary>
    public event Action<InputState>? StateChanged;

    /// <param name="x">De 0, el borde izquierdo de la pantalla, a 1, el derecho.</param>
    /// <param name="y">De 0, el borde de arriba, a 1, el de abajo.</param>
    /// <param name="held">Teclas que se mantienen.</param>
    public void Move(double x, double y, HeldKeys held)
    {
        var move = new PointerMove(Place(x, y), held);
        lock (_gate)
        {
            TimeSpan early = _moved == 0 ? TimeSpan.Zero : MoveEvery - Stopwatch.GetElapsedTime(_moved);
            if (early <= TimeSpan.Zero)
            {
                _waiting = null;
                Send(move);
            }
            else
            {
                if (_waiting is null)
                {
                    _ = SendLaterAsync(early);
                }

                _waiting = move; // solo importa el último
            }
        }
    }

    public void Press(PointerButton button, bool isDown, double x, double y, HeldKeys held) =>
        SendAt(MessageType.PointerButton, new PointerButtonChange(Place(x, y), button, isDown, held).Write());

    /// <param name="right">Pasos de la rueda hacia la derecha.</param>
    /// <param name="up">Pasos hacia arriba.</param>
    /// <param name="x">Dónde está el puntero.</param>
    /// <param name="y">Igual, hacia abajo.</param>
    /// <param name="held">Teclas que se mantienen.</param>
    public void Turn(double right, double up, double x, double y, HeldKeys held) =>
        SendAt(MessageType.PointerWheel, new PointerWheel(Place(x, y), Steps(right), Steps(up), held).Write());

    public void Press(RemoteKey key, bool isDown, HeldKeys held) =>
        Send(MessageType.Key, new KeyChange(key, default, isDown, held).Write());

    public void Press(char character, bool isDown, HeldKeys held) =>
        Send(MessageType.Key, new KeyChange(RemoteKey.Character, character, isDown, held).Write());

    /// <summary>Pulsa y suelta una combinación, como las que el PC de este lado se queda para sí.</summary>
    public void Tap(RemoteKey key, HeldKeys held)
    {
        Press(key, isDown: true, held);
        Press(key, isDown: false, held);
        Release();
    }

    public void Type(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        // Cada signo ocupa como mucho 4 bytes, y uno de los que van en dos partes no se puede cortar.
        string clean = string.Concat(text.Where(character => !char.IsControl(character)));
        for (int start = 0; start < clean.Length;)
        {
            int length = Math.Min(clean.Length - start, TypedText.MaximumBytes / 4);
            if (char.IsHighSurrogate(clean[start + length - 1]) && start + length < clean.Length)
            {
                length--;
            }

            Send(MessageType.Text, new TypedText(clean.Substring(start, length)).Write());
            start += length;
        }
    }

    /// <summary>Suelta todo lo que siga pulsado allí.</summary>
    public void Release() => Send(MessageType.InputRelease, default);

    internal bool Handle(Message message)
    {
        if (message.Type != MessageType.InputState)
        {
            return false;
        }

        StateChanged?.Invoke(InputStateChanged.Read(message).State);
        return true;
    }

    private static int Steps(double turned) =>
        (int)Math.Clamp(Math.Round(turned * PointerWheel.Step), -PointerWheel.Maximum, PointerWheel.Maximum);

    private PointerPlace Place(double x, double y) => new(_screen(), Part(x), Part(y));

    private static ushort Part(double place) => (ushort)Math.Round(Math.Clamp(place, 0, 1) * ushort.MaxValue);

    private async Task SendLaterAsync(TimeSpan wait)
    {
        await Task.Delay(wait).ConfigureAwait(false);
        lock (_gate)
        {
            if (_waiting is { } move)
            {
                _waiting = null;
                Send(move);
            }
        }
    }

    private void Send(PointerMove move)
    {
        _moved = Stopwatch.GetTimestamp();
        _link.Post(MessageType.PointerMove, move.Write());
    }

    /// <summary>Lo que se pulsa ya dice dónde. Un movimiento atrasado llegaría después y sacaría el puntero de su sitio.</summary>
    private void SendAt(MessageType type, ReadOnlyMemory<byte> payload)
    {
        lock (_gate)
        {
            _waiting = null;
            _link.Post(type, payload);
        }
    }

    /// <summary>Una tecla puede actuar donde esté el puntero, así que antes va el movimiento que falte.</summary>
    private void Send(MessageType type, ReadOnlyMemory<byte> payload)
    {
        lock (_gate)
        {
            if (_waiting is { } move)
            {
                _waiting = null;
                Send(move);
            }

            _link.Post(type, payload);
        }
    }
}
