using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using RemoteDevices.Link.Identity;
using RemoteDevices.Pc;
using RemoteDevices.Viewer.Text;

namespace RemoteDevices.Viewer.ViewModels;

/// <summary>PC emparejados. La lista sale del archivo donde se guardan; si se quita uno, desaparece aquí.</summary>
public sealed partial class PcListViewModel : ObservableObject
{
    private readonly PeerStore _known;

    /// <param name="connector">Con quién se empareja y dónde se guarda.</param>
    /// <param name="runOnUi">Lleva cada cambio al hilo de la ventana.</param>
    public PcListViewModel(IPcConnector connector, Action<Action> runOnUi)
    {
        ArgumentNullException.ThrowIfNull(connector);
        _known = connector.Known;
        Add = new AddPcViewModel(connector);
        Reload();
        _known.Changed += (_, _) => runOnUi(Reload);
        Add.Paired += (_, peer) =>
        {
            Reload();
            Selected = Items.FirstOrDefault(i => i.Id == peer.Id);
        };
    }

    public AddPcViewModel Add { get; }

    public ObservableCollection<PcViewModel> Items { get; } = [];

    [ObservableProperty]
    public partial PcViewModel? Selected { get; set; }

    /// <summary>Texto bajo el título: la lista está vacía o no se pudo leer.</summary>
    [ObservableProperty]
    public partial string? Message { get; private set; }

    private void Reload()
    {
        IReadOnlyList<TrustedPeer> known = _known.All;
        foreach (PcViewModel gone in Items.Where(i => !known.Contains(i.Peer)).ToList())
        {
            if (Selected == gone)
            {
                Selected = null;
            }

            Items.Remove(gone);
        }

        foreach (TrustedPeer peer in known.Where(p => Items.All(i => i.Peer != p)))
        {
            Items.Add(new PcViewModel(peer));
        }

        Message = Items.Count > 0 ? null : _known.IsDamaged ? UiText.PcsDamaged : UiText.PcsEmpty;
    }
}
