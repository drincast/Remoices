using Remoices.Link.Messages.Screen;

namespace Remoices.Viewer.Toolkit;

/// <summary>El puntero del otro PC. Los cambios llegan desde el hilo de la red.</summary>
public interface IRemoteCursor : IDisposable
{
    void Move(CursorPosition position);

    void Change(CursorShape shape);
}
