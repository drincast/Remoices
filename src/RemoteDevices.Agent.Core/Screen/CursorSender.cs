using RemoteDevices.Link.Messages;
using RemoteDevices.Link.Messages.Screen;
using RemoteDevices.Link.Transport;

namespace RemoteDevices.Agent.Core.Screen;

/// <summary>Sigue el puntero en su propio hilo y solo avisa de lo que cambia.</summary>
internal sealed class CursorSender : IDisposable
{
    private readonly ManualResetEventSlim _stop = new();
    private readonly Thread? _thread;

    public CursorSender(LinkSession session, ICursorReader? cursor, TimeSpan every)
    {
        if (cursor is null)
        {
            return;
        }

        _thread = new Thread(() => Follow(session, cursor, every)) { IsBackground = true, Name = "Agent cursor" };
        _thread.Start();
    }

    public void Dispose()
    {
        _stop.Set();
        _thread?.Join();
        _stop.Dispose();
    }

    private void Follow(LinkSession session, ICursorReader cursor, TimeSpan every)
    {
        CursorPosition? last = null;
        do
        {
            CursorPosition position;
            CursorShape? shape;
            try
            {
                cursor.Read(out position, out shape);
            }
            catch (ScreenUnavailableException)
            {
                continue; // la captura también lo nota, y es ella quien lo arregla
            }

            if (shape is not null)
            {
                session.Post(MessageType.CursorShape, shape.Write());
            }

            if (position != last)
            {
                last = position;
                session.Post(MessageType.CursorPosition, position.Write());
            }
        }
        while (!_stop.Wait(every));
    }
}
