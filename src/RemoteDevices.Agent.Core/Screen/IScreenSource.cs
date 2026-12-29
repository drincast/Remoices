using RemoteDevices.Link.Messages.Screen;

namespace RemoteDevices.Agent.Core.Screen;

/// <summary>Las pantallas de este PC. Cada sistema las lee a su manera.</summary>
public interface IScreenSource
{
    /// <summary>Las que hay ahora.</summary>
    IReadOnlyList<ScreenInfo> List();

    /// <summary>Empieza a leer una pantalla. Puede esperar a que la persona dé permiso.</summary>
    /// <param name="id">La que se pide. Vacío, o una que ya no está, da la principal.</param>
    /// <param name="state">Avisa de lo que pasa mientras se abre.</param>
    /// <param name="cancellation">Deja de esperar.</param>
    /// <exception cref="ScreenUnavailableException">No se puede ver.</exception>
    IScreenCapture Open(string id, Action<ScreenState> state, CancellationToken cancellation);
}

/// <summary>Una pantalla abierta. Se usa siempre desde el mismo hilo, salvo <see cref="ReadCursor"/>.</summary>
public interface IScreenCapture : IDisposable
{
    int Width { get; }

    int Height { get; }

    /// <summary>Espera a que cambie algo.</summary>
    /// <param name="wait">Cuánto esperar como mucho.</param>
    /// <param name="pixels">La pantalla entera. Solo vale hasta <see cref="Release"/> o la siguiente llamada.</param>
    /// <returns>Falso si no cambió nada.</returns>
    /// <exception cref="ScreenUnavailableException">Dejó de verse, o cambió de tamaño: hay que volver a abrirla.</exception>
    bool TryCapture(TimeSpan wait, out ScreenPixels pixels);

    /// <summary>Los píxeles ya se leyeron. Quien los comparte con el sistema puede devolverlos antes de que se compriman.</summary>
    void Release()
    {
    }

    /// <summary>El puntero, o null si este sistema lo dibuja dentro de la imagen. Se puede llamar desde otro hilo.</summary>
    ICursorReader? Cursor { get; }
}

/// <summary>Píxeles BGRA en memoria que administra quien captura.</summary>
/// <param name="Address">Primer píxel de la primera fila.</param>
/// <param name="Stride">Bytes de una fila a la siguiente.</param>
public readonly record struct ScreenPixels(nint Address, int Stride);

/// <summary>Lee el puntero del ratón.</summary>
public interface ICursorReader
{
    /// <param name="position">Dónde está, en píxeles de la pantalla abierta.</param>
    /// <param name="shape">Su dibujo, solo si cambió desde la lectura anterior.</param>
    void Read(out CursorPosition position, out CursorShape? shape);
}

/// <summary>La pantalla no se puede ver en este momento.</summary>
public sealed class ScreenUnavailableException : Exception
{
    public ScreenUnavailableException(ScreenState state, string message, Exception? innerException = null)
        : base(message, innerException) => State = state;

    public ScreenUnavailableException()
        : this(ScreenState.Failed, "La pantalla no se puede ver.")
    {
    }

    public ScreenUnavailableException(string message)
        : this(ScreenState.Failed, message)
    {
    }

    public ScreenUnavailableException(string message, Exception innerException)
        : this(ScreenState.Failed, message, innerException)
    {
    }

    /// <summary>Lo que se le dice al visor. <see cref="ScreenState.Showing"/> pide solo volver a abrirla.</summary>
    public ScreenState State { get; }
}
