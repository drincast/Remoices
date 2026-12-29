using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RemoteDevices.Core.Diagnostics;
using RemoteDevices.Link;
using RemoteDevices.Link.Messages;
using RemoteDevices.Link.Messages.Input;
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

/// <summary>Una combinación que se manda con un botón.</summary>
public sealed record PcShortcut(string Text, RemoteKey Key, HeldKeys Held)
{
    public static IReadOnlyList<PcShortcut> ForComputer { get; } =
    [
        new(UiText.PcWindowsKey, RemoteKey.MetaLeft, HeldKeys.None),
        new("Alt+Tab", RemoteKey.Tab, HeldKeys.Alt),
        new("Ctrl+Mayús+Esc", RemoteKey.Escape, HeldKeys.Control | HeldKeys.Shift),
        new("Alt+F4", RemoteKey.F4, HeldKeys.Alt),
    ];

    /// <summary>Los que un móvil tiene abajo o en sus gestos, y que con un ratón no son cómodos.</summary>
    public static IReadOnlyList<PcShortcut> ForPhone { get; } =
    [
        new(UiText.Back, RemoteKey.PhoneBack, HeldKeys.None),
        new(UiText.Home, RemoteKey.PhoneHome, HeldKeys.None),
        new(UiText.Recents, RemoteKey.PhoneRecents, HeldKeys.None),
    ];
}

/// <summary>Lo que se ve del otro PC mientras hay conexión: qué pantalla, con qué detalle y cómo va.</summary>
public sealed partial class PcPictureViewModel : ObservableObject
{
    // De sobra para trabajar en otro PC, y la mitad de gasto que con sesenta.
    private const int FramesPerSecond = 30;

    private static readonly TimeSpan MeasureEvery = TimeSpan.FromSeconds(1);

    private PcScreen? _screen;
    private PcInput? _input;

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

    /// <summary>El ratón y el teclado van al otro PC. Se conserva entre una conexión y otra.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Input))]
    public partial bool IsControlling { get; set; } = true;

    /// <summary>Por qué el otro PC no hace caso al ratón o al teclado.</summary>
    [ObservableProperty]
    public partial string? InputProblem { get; private set; }

    /// <summary>El otro equipo es un móvil con la app, no un PC con el agente.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Shortcuts), nameof(ShortcutsHelp))]
    public partial bool IsPhone { get; private set; }

    /// <summary>Hay algo que mostrar. Con una pantalla protegida no, para que no parezca que lo último sigue ahí.</summary>
    [ObservableProperty]
    public partial bool HasPicture { get; private set; }

    /// <summary>Por qué no hay imagen.</summary>
    [ObservableProperty]
    public partial string? Status { get; private set; }

    /// <summary>Mediciones del último segundo.</summary>
    [ObservableProperty]
    public partial string? Stats { get; private set; }

    public IReadOnlyList<PcShortcut> Shortcuts => IsPhone ? PcShortcut.ForPhone : PcShortcut.ForComputer;

    public string ShortcutsHelp => IsPhone ? UiText.PhoneSendKeysHelp : UiText.PcSendKeysHelp;

    public bool CanChoose => Screens.Count > 1;

    /// <summary>A dónde van el ratón y el teclado. Null si no hay conexión o solo se quiere ver.</summary>
    public PcInput? Input => IsControlling ? _input : null;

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
        connection.KindKnown += kind => Dispatcher.UIThread.Post(() => ShowKind(screen, kind));
        screen.ScreensChanged += screens => Dispatcher.UIThread.Post(() => ShowScreens(screen, screens));
        screen.StateChanged += state => Dispatcher.UIThread.Post(() => ShowState(screen, state));
        screen.CursorChanged += cursor.Change;
        screen.CursorMoved += cursor.Move;
        connection.Input.StateChanged += state => Dispatcher.UIThread.Post(() => ShowInput(connection.Input, state));
        (_screen, Surface, Cursor, Status, IsPhone) = (screen, surface, cursor, UiText.PcWaitingScreen, false);
        Take(connection.Input);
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
                Take(null);
                (Surface, Cursor, HasPicture, Status, Stats) = (null, null, false, null, null);
                (Screens, Selected) = ([], null);
            }

            await ended.CancelAsync();
            await measuring;
        }
    }

    partial void OnIsControllingChanged(bool value)
    {
        if (!value)
        {
            _input?.Release();
        }
    }

    /// <summary>Teclas que este PC se queda para sí, y que por eso van en botones.</summary>
    [RelayCommand]
    private void SendKeys(PcShortcut shortcut) => Input?.Tap(shortcut.Key, shortcut.Held);

    private void Take(PcInput? input)
    {
        (_input, InputProblem) = (input, null);
        OnPropertyChanged(nameof(Input));
    }

    private void ShowInput(PcInput from, InputState state)
    {
        if (_input == from)
        {
            InputProblem = UiText.PcInputState(state, IsPhone);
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

    private void ShowKind(PcScreen from, DeviceKind kind)
    {
        if (_screen == from)
        {
            IsPhone = kind == DeviceKind.Phone;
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
            Status = UiText.PcScreenState(state, IsPhone);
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
