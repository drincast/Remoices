using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RemoteDevices.Android.Devices;
using RemoteDevices.Viewer.Text;

namespace RemoteDevices.Viewer.ViewModels;

public sealed partial class DeviceListViewModel : ObservableObject
{
    /// <param name="monitor">Avisa de los cambios desde otro hilo.</param>
    /// <param name="setup">Panel para conseguir adb cuando falta.</param>
    /// <param name="wireless">Panel para conectar por Wi-Fi.</param>
    /// <param name="runOnUi">Lleva cada cambio al hilo de la ventana.</param>
    public DeviceListViewModel(IDeviceMonitor monitor, AdbSetupViewModel setup, WirelessViewModel wireless, Action<Action> runOnUi)
    {
        ArgumentNullException.ThrowIfNull(monitor);
        Setup = setup;
        Wireless = wireless;
        monitor.Changed += (_, snapshot) => runOnUi(() => Apply(snapshot));
    }

    public AdbSetupViewModel Setup { get; }

    public WirelessViewModel Wireless { get; }

    public ObservableCollection<DeviceViewModel> Items { get; } = [];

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
        Synchronize(snapshot.Devices);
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
            { Devices.Count: > 0 } or { Status: MonitorStatus.AdbNotFound } => null,
            { Status: MonitorStatus.Starting } => UiText.Searching,
            { Status: MonitorStatus.Failed } => $"{UiText.AdbFailed}\n\n{snapshot.Error}",
            _ => UiText.NoDevices,
        };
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
