using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using RemoteDevices.Core.Diagnostics;
using RemoteDevices.Link;
using RemoteDevices.Link.Messages.Screen;
using RemoteDevices.Pc;
using RemoteDevices.Video;
using RemoteDevices.Viewer.Text;
using RemoteDevices.Viewer.Video;

namespace RemoteDevices.Viewer.ViewModels;

/// <summary>Una pantalla del otro PC, como se ofrece en la lista.</summary>
public sealed record PcScreenChoice(string Id, string Text)
{
    public override string ToString() => Text;
}

/// <summary>Lo que se ve del otro PC mientras hay conexión: qué pantalla, con qué detalle y cómo va.</summary>
public sealed partial class PcPictureViewModel : ObservableObject
{
    // De sobra para trabajar en otro PC, y la mitad de gasto que con sesenta.
    private const int FramesPerSecond = 30;

    private static readonly TimeSpan MeasureEvery = TimeSpan.FromSeconds(1);

    private PcScreen? _screen;

    /// <summary>Las pantallas del otro PC. Vacía hasta que las dice.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanChoose))]
    public partial IReadOnlyList<PcScreenChoice> Screens { get; private set; } = [];

    /// <summary>La que se ve. La lista de la ventana la deja en null un instante cuando cambian las pantallas.</summary>
    [ObservableProperty]
    public partial PcScreenChoice? Selected { get; set; }

    /// <summary>A la mitad de tamaño.</summary>
    [ObservableProperty]
    public partial bool IsLight { get; set; }

    [ObservableProperty]
    public partial VideoSurface? Surface { get; private set; }

    [ObservableProperty]
    public partial RemoteCursor? Cursor { get; private set; }

    /// <summary>Hay algo que mostrar. Con una pantalla protegida no, para que no parezca que lo último sigue ahí.</summary>
    [ObservableProperty]
    public partial bool HasPicture { get; private set; }

    /// <summary>Por qué no hay imagen.</summary>
    [ObservableProperty]
    public partial string? Status { get; private set; }

    /// <summary>Mediciones del último segundo.</summary>
    [ObservableProperty]
    public partial string? Stats { get; private set; }

    public bool CanChoose => Screens.Count > 1;

    /// <summary>Muestra la pantalla hasta que se cancele o se corte la conexión.</summary>
    /// <exception cref="LinkException">Se cortó.</exception>
    public async Task RunAsync(PcConnection connection, CancellationToken stop)
    {
        ArgumentNullException.ThrowIfNull(connection);
        PcScreen screen = connection.Screen;
        var meter = new PlaybackMeter();
        using var surface = new VideoSurface(meter);
        using var cursor = new RemoteCursor();
        surface.Updated += OnPicture;
        screen.ScreensChanged += screens => Dispatcher.UIThread.Post(() => ShowScreens(screen, screens));
        screen.StateChanged += state => Dispatcher.UIThread.Post(() => ShowState(screen, state));
        screen.CursorChanged += cursor.Change;
        screen.CursorMoved += cursor.Move;
        (_screen, Surface, Cursor, Status) = (screen, surface, cursor, UiText.PcWaitingScreen);
        using var ended = CancellationTokenSource.CreateLinkedTokenSource(stop);
        Task measuring = MeasureAsync(connection, meter, ended.Token);
        try
        {
            connection.Start();

            // Fuera del hilo de la ventana, porque decodificar ocupa varios milisegundos.
            await Task.Run(() => VideoPlayer.PlayAsync(screen, surface, meter, copy: null, stop), CancellationToken.None);
        }
        finally
        {
            if (_screen == screen)
            {
                _screen = null;
                (Surface, Cursor, HasPicture, Status, Stats) = (null, null, false, null, null);
                (Screens, Selected) = ([], null);
            }

            await ended.CancelAsync();
            await measuring;
        }
    }

    partial void OnSelectedChanged(PcScreenChoice? value) => Ask();

    partial void OnIsLightChanged(bool value) => Ask();

    private void Ask()
    {
        if (Selected is { } selected)
        {
            _screen?.Show(new StartScreen(selected.Id, IsLight, FramesPerSecond));
        }
    }

    /// <summary>Al conectar elige la principal. Después conserva la elegida mientras exista.</summary>
    private void ShowScreens(PcScreen from, IReadOnlyList<ScreenInfo> screens)
    {
        if (_screen != from)
        {
            return;
        }

        string? wanted = Selected?.Id;
        Screens = [.. screens.Select(screen => new PcScreenChoice(screen.Id, UiText.PcScreenName(screen.Name, screen.Width, screen.Height)))];
        int index = screens.ToList().FindIndex(screen => screen.Id == wanted);
        if (index < 0)
        {
            index = screens.ToList().FindIndex(screen => screen.IsPrimary);
        }

        Selected = Screens.ElementAtOrDefault(Math.Max(0, index));
    }

    private void ShowState(PcScreen from, ScreenState state)
    {
        if (_screen == from)
        {
            Status = UiText.PcScreenState(state);
            HasPicture = state == ScreenState.Showing && Surface is { Size.Width: > 0 };
        }
    }

    private void OnPicture(object? sender, EventArgs e)
    {
        // Llegan después del aviso de que se ve, así que una imagen atrasada no tapa una pantalla protegida.
        if (sender == Surface && Status is null or UiText.PcWaitingScreen)
        {
            (HasPicture, Status) = (true, null);
        }
    }

    private async Task MeasureAsync(PcConnection connection, PlaybackMeter meter, CancellationToken stop)
    {
        var load = new ProcessLoadMeter();
        try
        {
            while (true)
            {
                await Task.Delay(MeasureEvery, stop);
                PlaybackStats video = meter.Take();
                ProcessLoad mine = load.Read();
                if (video.Width > 0)
                {
                    Stats = UiText.PcReading(video, connection.RoundTrip, mine);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Terminó la conexión.
        }
    }
}
