using RemoteDevices.Link.Messages.Input;

namespace RemoteDevices.Agent.Core.Input;

/// <summary>Para un escritorio que solo deja ver. El visor lo explica.</summary>
public sealed class NoInput : IInputDevice
{
    public InputState State => InputState.ViewOnly;

    public void Move(PointerPlace place)
    {
    }

    public void Press(PointerButton button, bool isDown)
    {
    }

    public void Turn(int right, int up)
    {
    }

    public void Press(RemoteKey key, bool isDown)
    {
    }

    public void Press(char character, bool isDown)
    {
    }

    public void Type(string text)
    {
    }

    public void Dispose()
    {
    }
}
