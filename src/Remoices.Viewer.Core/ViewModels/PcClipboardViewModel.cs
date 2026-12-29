using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Remoices.Link.Messages.Clipboard;
using Remoices.Pc;
using Remoices.Viewer.Services;
using Remoices.Viewer.Text;

namespace Remoices.Viewer.ViewModels;

/// <summary>
/// Lo que se copia en un PC queda copiado en el otro, si la persona quiere y además lo está manejando. Lo de este PC se manda al
/// volver a la ventana, que es cuando puede hacer falta allí.
/// </summary>
public sealed partial class PcClipboardViewModel : ObservableObject
{
    private readonly IPcClipboard _clipboard;
    private readonly Action<Action> _post;
    private PcSharedClipboard? _other;
    private PcPictureViewModel? _picture;
    private bool _isShared;
    private ClipboardText? _last;

    public PcClipboardViewModel(IPcClipboard clipboard, PreferencesViewModel preferences, Action<Action> post)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        (_clipboard, Preferences, _post) = (clipboard, preferences, post);
        preferences.Changed += (_, _) => Apply();
    }

    public PreferencesViewModel Preferences { get; }

    /// <summary>Algo copiado que no pasó, y por qué.</summary>
    [ObservableProperty]
    public partial string? Notice { get; private set; }

    /// <summary>Empieza con una conexión.</summary>
    public void Open(PcSharedClipboard other, PcPictureViewModel picture)
    {
        ArgumentNullException.ThrowIfNull(other);
        ArgumentNullException.ThrowIfNull(picture);
        (_other, _picture) = (other, picture);
        other.Copied += text => _post(() => _ = TakeAsync(other, text));
        other.StateChanged += state => _post(() => ShowState(other, state));
        picture.PropertyChanged += OnPictureChanged;
        Apply();
    }

    public void Close(PcSharedClipboard other)
    {
        if (_other == other)
        {
            _picture?.PropertyChanged -= OnPictureChanged;
            (_other, _picture, _isShared, _last, Notice) = (null, null, false, null, null);
        }
    }

    /// <summary>Manda lo copiado en este PC, si es otra cosa que la última que pasó en cualquiera de los dos sentidos.</summary>
    public async Task OfferAsync()
    {
        PcSharedClipboard? other = _other;
        if (!_isShared || await _clipboard.ReadAsync() is not { Length: > 0 } copied || !_isShared || _other != other)
        {
            return;
        }

        ClipboardText? text = ClipboardText.From(copied);
        if (text is null)
        {
            Notice = UiText.PcClipboardTooLong;
        }
        else if (text.Text.Length > 0 && text != _last)
        {
            (_last, Notice) = (text, null);
            await other!.WriteAsync(text);
        }
    }

    private void OnPictureChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PcPictureViewModel.IsControlling))
        {
            Apply();
        }
    }

    private void Apply()
    {
        bool wanted = _other is not null && Preferences.ShareClipboard && _picture is { IsControlling: true };
        if (wanted != _isShared)
        {
            (_isShared, _last, Notice) = (wanted, null, null);
            _other?.Share(wanted);
            _ = OfferAsync();
        }
    }

    private async Task TakeAsync(PcSharedClipboard from, ClipboardText text)
    {
        if (_other == from && _isShared)
        {
            (_last, Notice) = (text, null);
            await _clipboard.WriteAsync(text.Text.Replace("\n", Environment.NewLine, StringComparison.Ordinal));
        }
    }

    private void ShowState(PcSharedClipboard from, ClipboardState state)
    {
        if (_other == from && _isShared)
        {
            Notice = UiText.PcClipboardState(state);
        }
    }
}
