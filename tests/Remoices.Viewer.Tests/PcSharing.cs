using Remoices.Link.Files;
using Remoices.Pc;
using Remoices.Viewer.Services;
using Remoices.Viewer.ViewModels;

namespace Remoices.Viewer.Tests;

/// <summary>Lo que el visor comparte con otro PC, con un portapapeles, un diálogo y una carpeta inventados.</summary>
internal sealed class PcSharing : IFilePicker
{
    private readonly AvaloniaToolkit _toolkit = new();

    public StubClipboard Clipboard { get; } = new();

    public PreferencesViewModel Preferences { get; } = new(new StubStore<Preferences>(new Preferences()));

    public IReadOnlyList<OutgoingFile> Chosen { get; set; } = [];

    /// <summary>Donde se guarda lo que llega.</summary>
    public string Folder { get; init; } = "no se usa";

    public static PcScreenViewModel Screen(IPcConnector pcs, PcViewModel? pc = null) => new PcSharing().For(pcs, pc);

    public PcScreenViewModel For(IPcConnector pcs, PcViewModel? pc) =>
        new(pcs, _toolkit, new PcClipboardViewModel(Clipboard, Preferences, _toolkit.Post),
            new PcTransferViewModel(this, new ReceivedFolder(Folder), _toolkit.Post)) { Pc = pc };

    public Task<IReadOnlyList<OutgoingFile>> PickAsync() => Task.FromResult(Chosen);
}
