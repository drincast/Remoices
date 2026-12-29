using RemoteDevices.Agent.Core.Input;
using RemoteDevices.Link.Messages.Input;

namespace RemoteDevices.Agent.Tests;

/// <summary>Un ratón y un teclado que solo apuntan lo que les mandan.</summary>
internal sealed class StubInput : IInputDevice
{
    private readonly Lock _gate = new();
    private readonly List<string> _done = [];

    public InputState State { get; set; } = InputState.Ready;

    /// <summary>El sistema no acepta nada.</summary>
    public bool Refuses { get; set; }

    /// <summary>Lo que pasó, en orden. «+» es abajo y «-» es arriba.</summary>
    public string Done
    {
        get
        {
            lock (_gate)
            {
                return string.Join(' ', _done);
            }
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _done.Clear();
        }
    }

    public void Move(PointerPlace place) => Add($"{place.ScreenId}:{place.In(101, 101)}".Replace(" ", string.Empty, StringComparison.Ordinal));

    public void Press(PointerButton button, bool isDown) => Add((isDown ? "+" : "-") + button);

    public void Turn(int right, int up) => Add($"wheel({right},{up})");

    public void Press(RemoteKey key, bool isDown) => Add((isDown ? "+" : "-") + key);

    public void Press(char character, bool isDown) => Add((isDown ? "+" : "-") + character);

    public void Type(string text) => Add($"«{text}»");

    public bool IsClosed { get; private set; }

    public void Dispose() => IsClosed = true;

    private void Add(string what)
    {
        if (Refuses)
        {
            throw new InputRefusedException();
        }

        lock (_gate)
        {
            _done.Add(what);
        }
    }
}
