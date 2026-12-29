using RemoteDevices.Agent.Core.Clipboard;
using RemoteDevices.Link.Messages.Clipboard;

namespace RemoteDevices.Agent.Tests;

/// <summary>Un portapapeles inventado. Como los de verdad, también avisa de lo que se le pone.</summary>
internal sealed class StubClipboardDevice : IClipboardDevice
{
    public event Action<string>? Copied;

    public event Action? StateChanged;

    public ClipboardState State { get; private set; } = ClipboardState.Ready;

    public bool IsWatched { get; private set; }

    public string Text { get; private set; } = "lo de antes";

    public int Writes { get; private set; }

    public void Watch(bool isOn) => IsWatched = isOn;

    public void Write(string text)
    {
        Writes++;
        Copy(text);
    }

    public void Copy(string text)
    {
        Text = text;
        Copied?.Invoke(text);
    }

    public void Change(ClipboardState state)
    {
        State = state;
        StateChanged?.Invoke();
    }
}
