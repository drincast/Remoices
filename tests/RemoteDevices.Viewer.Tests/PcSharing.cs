using RemoteDevices.Link.Files;
using RemoteDevices.Pc;
using RemoteDevices.Viewer.Services;
using RemoteDevices.Viewer.ViewModels;

namespace RemoteDevices.Viewer.Tests;

/// <summary>Lo que el visor comparte con otro PC, con un portapapeles, un diálogo y una carpeta inventados.</summary>
internal sealed class PcSharing : IFilePicker
{
    public StubClipboard Clipboard { get; } = new();

    public PreferencesViewModel Preferences { get; } = new(new StubStore<Preferences>(new Preferences()));

    public IReadOnlyList<OutgoingFile> Chosen { get; set; } = [];

    /// <summary>Donde se guarda lo que llega.</summary>
    public string Folder { get; init; } = "no se usa";

    public static PcScreenViewModel Screen(IPcConnector pcs, PcViewModel? pc = null) => new PcSharing().For(pcs, pc);

    public PcScreenViewModel For(IPcConnector pcs, PcViewModel? pc) =>
        new(pcs, new PcClipboardViewModel(Clipboard, Preferences), new PcTransferViewModel(this, new ReceivedFolder(Folder))) { Pc = pc };

    public Task<IReadOnlyList<OutgoingFile>> PickAsync() => Task.FromResult(Chosen);
}
