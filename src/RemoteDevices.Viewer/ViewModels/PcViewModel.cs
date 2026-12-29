using RemoteDevices.Link.Identity;

namespace RemoteDevices.Viewer.ViewModels;

/// <summary>Un PC de la lista.</summary>
public sealed class PcViewModel(TrustedPeer peer)
{
    public TrustedPeer Peer { get; } = peer;

    public string Id => Peer.Id;

    public string Name => Peer.Name;

    public string Address => Peer.Address ?? string.Empty;
}
