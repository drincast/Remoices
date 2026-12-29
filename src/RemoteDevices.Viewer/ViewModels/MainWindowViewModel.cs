using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using RemoteDevices.Core;

namespace RemoteDevices.Viewer.ViewModels;

/// <summary>
/// La ventana: a la izquierda los móviles y los PC, a la derecha lo elegido. Solo hay una cosa a la derecha: elegir un
/// PC suelta el móvil, y abrir un panel cierra el otro.
/// </summary>
public sealed class MainWindowViewModel : ObservableObject
{
    public MainWindowViewModel(DeviceListViewModel devices, ScreenViewModel screen, PcListViewModel pcs, PcScreenViewModel pcScreen)
    {
        ArgumentNullException.ThrowIfNull(devices);
        ArgumentNullException.ThrowIfNull(screen);
        ArgumentNullException.ThrowIfNull(pcs);
        ArgumentNullException.ThrowIfNull(pcScreen);
        (Devices, Screen, Pcs, PcScreen) = (devices, screen, pcs, pcScreen);
        devices.PropertyChanged += OnPhoneChosen;
        pcs.PropertyChanged += OnPcChosen;
        devices.Wireless.PropertyChanged += OnPanelChanged;
        pcs.Add.PropertyChanged += OnPanelChanged;
    }

    public string Title { get; } = $"{ProductInfo.Name} {ProductInfo.Version}";

    public DeviceListViewModel Devices { get; }

    public ScreenViewModel Screen { get; }

    public PcListViewModel Pcs { get; }

    public PcScreenViewModel PcScreen { get; }

    public bool ShowsPhone => !IsPanelOpen && Pcs.Selected is null;

    public bool ShowsPc => !IsPanelOpen && Pcs.Selected is not null;

    private bool IsPanelOpen => Devices.Wireless.IsOpen || Pcs.Add.IsOpen;

    private void OnPhoneChosen(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DeviceListViewModel.Selected))
        {
            Screen.Device = Devices.Selected;
            if (Devices.Selected is not null)
            {
                Pcs.Selected = null;
                Pcs.Add.Close();
            }
        }
    }

    private void OnPcChosen(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PcListViewModel.Selected))
        {
            PcScreen.Pc = Pcs.Selected;
            Devices.ProposesPhone = Pcs.Selected is null;
            if (Pcs.Selected is not null)
            {
                Devices.Selected = null;
                Devices.Wireless.Close();
                Pcs.Add.Close();
            }

            RefreshRight();
        }
    }

    private void OnPanelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(WirelessViewModel.IsOpen))
        {
            return;
        }

        if (sender == Pcs.Add && Pcs.Add.IsOpen)
        {
            Devices.Wireless.Close();
        }
        else if (sender == Devices.Wireless && Devices.Wireless.IsOpen)
        {
            Pcs.Add.Close();
        }

        RefreshRight();
    }

    private void RefreshRight()
    {
        OnPropertyChanged(nameof(ShowsPhone));
        OnPropertyChanged(nameof(ShowsPc));
    }
}
