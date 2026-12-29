using CommunityToolkit.Mvvm.ComponentModel;
using RemoteDevices.Viewer.Services;

namespace RemoteDevices.Viewer.ViewModels;

/// <summary>Lo que se comparte entre este PC y el móvil u otro PC. Cada cambio se guarda.</summary>
public sealed partial class PreferencesViewModel : ObservableObject
{
    private readonly ISettingsStore<Preferences> _store;

    public PreferencesViewModel(ISettingsStore<Preferences> store)
    {
        ArgumentNullException.ThrowIfNull(store);
        Preferences saved = store.Load();
        ShareClipboard = saved.ShareClipboard;
        Sound = saved.Sound;
        _store = store; // al final, para no guardar lo que se acaba de leer
    }

    /// <summary>La persona cambió algo.</summary>
    public event EventHandler? Changed;

    [ObservableProperty]
    public partial bool ShareClipboard { get; set; }

    [ObservableProperty]
    public partial bool Sound { get; set; }

    partial void OnShareClipboardChanged(bool value) => Apply();

    partial void OnSoundChanged(bool value) => Apply();

    private void Apply()
    {
        // El constructor también pasa por aquí, cuando todavía no hay dónde guardar.
        if (_store is not null)
        {
            _store.Save(new Preferences { ShareClipboard = ShareClipboard, Sound = Sound });
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
