using CommunityToolkit.Mvvm.ComponentModel;
using RemoteDevices.Viewer.Services;
using RemoteDevices.Viewer.Text;

namespace RemoteDevices.Viewer.ViewModels;

/// <summary>Una opción de una lista: el valor y cómo se lee.</summary>
public sealed record Choice(int Value, string Text)
{
    public override string ToString() => Text;
}

/// <summary>Resolución, fluidez y calidad del video. Cada cambio se guarda.</summary>
public sealed partial class QualityViewModel : ObservableObject
{
    private readonly ISettingsStore<VideoQuality> _store;

    public QualityViewModel(ISettingsStore<VideoQuality> store)
    {
        ArgumentNullException.ThrowIfNull(store);
        VideoQuality saved = store.Load();
        var normal = new VideoQuality();
        Size = Pick(Sizes, saved.MaxSize, normal.MaxSize);
        FrameRate = Pick(FrameRates, saved.FramesPerSecond, normal.FramesPerSecond);
        BitRate = Pick(BitRates, saved.Megabits, normal.Megabits);
        _store = store; // al final, para no guardar lo que se acaba de leer
    }

    /// <summary>La persona eligió otra calidad.</summary>
    public event EventHandler? Changed;

    public IReadOnlyList<Choice> Sizes { get; } =
        [new(0, UiText.OriginalSize), .. new[] { 1920, 1280, 960 }.Select(n => new Choice(n, UiText.MaxSize(n)))];

    public IReadOnlyList<Choice> FrameRates { get; } = [.. new[] { 60, 30, 15 }.Select(n => new Choice(n, UiText.FrameRate(n)))];

    public IReadOnlyList<Choice> BitRates { get; } = [.. new[] { 16, 8, 4, 2 }.Select(n => new Choice(n, UiText.BitRate(n)))];

    [ObservableProperty]
    public partial Choice Size { get; set; }

    [ObservableProperty]
    public partial Choice FrameRate { get; set; }

    [ObservableProperty]
    public partial Choice BitRate { get; set; }

    public VideoQuality Quality => new(Size.Value, FrameRate.Value, BitRate.Value);

    partial void OnSizeChanged(Choice value) => Apply();

    partial void OnFrameRateChanged(Choice value) => Apply();

    partial void OnBitRateChanged(Choice value) => Apply();

    private static Choice Pick(IReadOnlyList<Choice> choices, int value, int normal) =>
        choices.FirstOrDefault(c => c.Value == value) ?? choices.First(c => c.Value == normal);

    private void Apply()
    {
        // El constructor también pasa por aquí, cuando todavía no hay dónde guardar.
        if (_store is not null)
        {
            _store.Save(Quality);
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
