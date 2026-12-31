using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Remoices.Android.Devices;
using Remoices.Viewer.Text;

namespace Remoices.Viewer.ViewModels;

/// <summary>El grupo plegable de los emuladores que no contestan.</summary>
/// <param name="runOnUi">Lleva cada cambio al hilo de la ventana.</param>
/// <param name="clock">Mide la espera antes de quitar uno.</param>
public sealed partial class SilentEmulatorsViewModel(Action<Action> runOnUi, TimeProvider clock) : ObservableObject
{
    /// <summary>
    /// Lo que se conserva uno que adb ya no nombra. Si el programa le corta, adb lo quita y vuelve a probar un segundo después;
    /// sin esta espera, el grupo parpadearía.
    /// </summary>
    public static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    /// <summary>Ordenados por puerto.</summary>
    public ObservableCollection<SilentEmulatorViewModel> Items { get; } = [];

    public string Title => UiText.SilentEmulators(Items.Count);

    public bool IsEmpty => Items.Count == 0;

    [ObservableProperty]
    public partial bool IsExpanded { get; set; }

    /// <param name="silent">Los que adb nombra ahora y no contestan.</param>
    /// <param name="listed">Los que ya se ven en la lista de móviles, para no repetirlos.</param>
    internal void Show(IReadOnlyList<AndroidDevice> silent, IReadOnlyCollection<string> listed)
    {
        foreach (SilentEmulatorViewModel item in Items.ToList())
        {
            if (listed.Contains(item.Serial))
            {
                Items.Remove(item);
            }
            else if (silent.Any(d => d.Serial == item.Serial))
            {
                item.Absence = null;
            }
            else if (item.Absence is null)
            {
                item.Absence = new object();
                _ = ForgetLaterAsync(item, item.Absence);
            }
        }

        foreach (AndroidDevice added in silent.Where(d => Items.All(i => i.Serial != d.Serial)))
        {
            int port = added.EmulatorPort!.Value;
            Items.Insert(Items.Count(i => i.Port < port), new SilentEmulatorViewModel(added.Serial, port));
        }

        CountChanged();
    }

    internal void Clear()
    {
        Items.Clear();
        CountChanged();
    }

    private async Task ForgetLaterAsync(SilentEmulatorViewModel item, object absence)
    {
        await Task.Delay(Patience, clock).ConfigureAwait(false);
        runOnUi(() =>
        {
            // Si volvió y se fue otra vez, esa ausencia tiene su propia espera.
            if (item.Absence == absence)
            {
                Items.Remove(item);
                CountChanged();
            }
        });
    }

    private void CountChanged()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(IsEmpty));
    }
}

public sealed class SilentEmulatorViewModel(string serial, int port)
{
    public string Serial { get; } = serial;

    public int Port { get; } = port;

    public string Help { get; } = UiText.SilentEmulatorHelp(port);

    /// <summary>Distingue una ausencia de otra. Nulo mientras adb lo nombra.</summary>
    internal object? Absence { get; set; }
}
