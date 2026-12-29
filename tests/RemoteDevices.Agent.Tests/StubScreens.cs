using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using RemoteDevices.Agent.Core.Screen;
using RemoteDevices.Link.Messages.Screen;

namespace RemoteDevices.Agent.Tests;

/// <summary>Pantallas inventadas, de un solo color cada vez.</summary>
internal sealed class StubScreens : IScreenSource
{
    private readonly BlockingCollection<Func<uint>> _changes = [];

    public IReadOnlyList<ScreenInfo> Screens { get; set; } =
        [new ScreenInfo("one", "Pantalla 1", 320, 200, true), new ScreenInfo("two", "Pantalla 2", 640, 400, false)];

    public ConcurrentQueue<string> Opened { get; } = new();

    /// <summary>Si existe, no deja abrir ninguna.</summary>
    public ScreenUnavailableException? Refusal { get; set; }

    /// <summary>Pinta la pantalla. El color va como 0xRRGGBB.</summary>
    public void Paint(uint color) => _changes.Add(() => color);

    /// <summary>La captura falla en cuanto se mire.</summary>
    public void Break(ScreenState state) => _changes.Add(() => throw new ScreenUnavailableException(state, "Prueba."));

    public IReadOnlyList<ScreenInfo> List() => Screens;

    public IScreenCapture Open(string id, Action<ScreenState> state, CancellationToken cancellation)
    {
        Opened.Enqueue(id);
        return Refusal is { } refusal
            ? throw refusal
            : new Capture(this, Screens.FirstOrDefault(screen => screen.Id == id, Screens[0]));
    }

    private sealed class Capture(StubScreens source, ScreenInfo screen) : IScreenCapture, ICursorReader
    {
        private readonly nint _memory = Marshal.AllocHGlobal(screen.Width * screen.Height * 4);
        private bool _started;
        private bool _hasShape;

        public int Width => screen.Width;

        public int Height => screen.Height;

        public ICursorReader? Cursor => this;

        public unsafe bool TryCapture(TimeSpan wait, out ScreenPixels pixels)
        {
            pixels = new ScreenPixels(_memory, Width * 4);
            Func<uint>? change = null;
            if (_started && !source._changes.TryTake(out change, wait))
            {
                return false;
            }

            _started = true;
            new Span<uint>((void*)_memory, Width * Height).Fill(change?.Invoke() ?? 0);
            return true;
        }

        public void Read(out CursorPosition position, out CursorShape? shape)
        {
            position = new CursorPosition(true, 10, 20, Width, Height);
            shape = _hasShape ? null : new CursorShape(1, 1, 0, 0, new byte[] { 1, 2, 3, 4 });
            _hasShape = true;
        }

        public void Dispose() => Marshal.FreeHGlobal(_memory);
    }
}
