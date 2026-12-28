using CommunityToolkit.Mvvm.ComponentModel;
using RemoteDevices.Viewer.Services;

namespace RemoteDevices.Viewer.ViewModels;

/// <summary>Lo que se comparte entre el móvil y el PC. Cada cambio se guarda.</summary>
public sealed partial class PreferencesViewModel : ObservableObject
{
    private readonly ISettingsStore<Preferences> _store;

    public PreferencesViewModel(ISettingsStore<Preferences> store)
    {
        ArgumentNullException.ThrowIfNull(store);
        Preferences saved = store.Load();
        ShareClipboard = saved.ShareClipboard;
        _store = store; // al final, para no guardar lo que se acaba de leer
    }

    /// <summary>La persona cambió algo.</summary>
    public event EventHandler? Changed;

    [ObservableProperty]
    public partial bool ShareClipboard { get; set; }

    partial void OnShareClipboardChanged(bool value) => Apply();

    private void Apply()
    {
        // El constructor también pasa por aquí, cuando todavía no hay dónde guardar.
        if (_store is not null)
        {
            _store.Save(new Preferences { ShareClipboard = ShareClipboard });
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
