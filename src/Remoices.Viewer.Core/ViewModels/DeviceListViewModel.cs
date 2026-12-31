using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Remoices.Android.Devices;
using Remoices.Viewer.Text;

namespace Remoices.Viewer.ViewModels;

public sealed partial class DeviceListViewModel : ObservableObject
{
    private readonly Action<Action> _runOnUi;
    private IReadOnlyList<AndroidDevice> _connected = [];

    /// <param name="monitor">Avisa de los cambios desde otro hilo.</param>
    /// <param name="setup">Panel para conseguir adb cuando falta.</param>
    /// <param name="wireless">Panel para conectar por Wi-Fi.</param>
    /// <param name="runOnUi">Lleva cada cambio al hilo de la ventana.</param>
    public DeviceListViewModel(
        IDeviceMonitor monitor, AdbSetupViewModel setup, WirelessViewModel wireless, Action<Action> runOnUi, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(monitor);
        Setup = setup;
        Wireless = wireless;
        SilentEmulators = new SilentEmulatorsViewModel(runOnUi, clock);
        _runOnUi = runOnUi;
        monitor.Changed += (_, snapshot) => runOnUi(() => Apply(snapshot));
    }

    public AdbSetupViewModel Setup { get; }

    public WirelessViewModel Wireless { get; }

    public ObservableCollection<DeviceViewModel> Items { get; } = [];

    /// <summary>Aparte de los móviles, porque casi siempre son otro programa y no se pueden usar.</summary>
    public SilentEmulatorsViewModel SilentEmulators { get; }

    /// <summary>Si propone un móvil cuando no hay ninguno elegido. Se apaga mientras la persona mira otra cosa.</summary>
    public bool ProposesPhone { get; set; } = true;

    [ObservableProperty]
    public partial DeviceViewModel? Selected { get; set; }

    /// <summary>Texto que reemplaza a la lista cuando está vacía.</summary>
    [ObservableProperty]
    public partial string? Message { get; private set; } = UiText.Searching;

    [ObservableProperty]
    public partial bool NeedsAdb { get; private set; }

    [RelayCommand]
    private Task DisconnectAsync(DeviceViewModel device) => Wireless.DisconnectAsync(device.Serial);

    private void Apply(DeviceSnapshot snapshot)
    {
        HashSet<string> readyBefore = [.. Items.Where(i => i.IsReady).Select(i => i.Serial)];
        _connected = snapshot.Devices;
        Arrange();
        if (snapshot.Status != MonitorStatus.Running)
        {
            SilentEmulators.Clear(); // sin adb no se sabe nada de ellos
        }

        if (Wireless.IsOpen && Items.FirstOrDefault(i => i.IsReady && i.IsWireless && !readyBefore.Contains(i.Serial)) is { } joined)
        {
            // Es el que el usuario estaba esperando.
            Selected = joined;
            Wireless.Close();
        }

        // Conserva lo que eligió el usuario; si ya no está, propone el primero que se pueda usar.
        if (ProposesPhone)
        {
            Selected ??= Items.FirstOrDefault(i => i.IsReady) ?? Items.FirstOrDefault();
        }

        NeedsAdb = snapshot.Status == MonitorStatus.AdbNotFound;
        Message = snapshot switch
        {
            _ when Items.Count > 0 => null,
            { Status: MonitorStatus.AdbNotFound } => null,
            { Status: MonitorStatus.Starting } => UiText.Searching,
            { Status: MonitorStatus.Failed } => $"{UiText.AdbFailed}\n\n{snapshot.Error}",
            _ => UiText.NoDevices,
        };
    }

    partial void OnSelectedChanged(DeviceViewModel? oldValue, DeviceViewModel? newValue)
    {
        if (oldValue is { Device.IsSilentEmulator: true })
        {
            // Después, porque la lista no se puede cambiar mientras avisa de lo elegido.
            _runOnUi(Arrange);
        }
    }

    /// <summary>
    /// Reparte entre la lista y el grupo. El emulador elegido que deja de contestar sigue en su sitio hasta elegir otra cosa:
    /// si se fuera, la ventana saltaría a otro móvil mientras la persona lo está usando.
    /// </summary>
    private void Arrange()
    {
        ILookup<bool, AndroidDevice> silent = _connected.ToLookup(d => d.IsSilentEmulator && d.Serial != Selected?.Serial);
        Synchronize([.. silent[false]]);
        SilentEmulators.Show([.. silent[true]], [.. silent[false].Select(d => d.Serial)]);
    }

    /// <summary>Actualiza cada móvil en su sitio, para que un cambio en uno no toque la selección ni a los demás.</summary>
    private void Synchronize(IReadOnlyList<AndroidDevice> devices)
    {
        foreach (DeviceViewModel gone in Items.Where(i => devices.All(d => d.Serial != i.Serial)).ToList())
        {
            if (Selected == gone)
            {
                Selected = null;
            }

            Items.Remove(gone);
        }

        for (int index = 0; index < devices.Count; index++)
        {
            AndroidDevice device = devices[index];
            if (Items.FirstOrDefault(i => i.Serial == device.Serial) is { } known)
            {
                known.Device = device;
            }
            else
            {
                Items.Insert(Math.Min(index, Items.Count), new DeviceViewModel(device));
            }
        }
    }
}
