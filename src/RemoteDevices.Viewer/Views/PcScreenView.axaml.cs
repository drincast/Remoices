using Avalonia;
using Avalonia.Controls;
using RemoteDevices.Viewer.ViewModels;

namespace RemoteDevices.Viewer.Views;

public sealed partial class PcScreenView : UserControl
{
    public PcScreenView() => InitializeComponent();

    private PcTransferViewModel? Transfers => (DataContext as PcScreenViewModel)?.Transfers;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        FileDrop.Attach(this, PcDropHint, () => Transfers is { CanSend: true }, (files, hasFolders) => Transfers?.Send(files, hasFolders));
        if (TopLevel.GetTopLevel(this) is Window window)
        {
            // La persona viene de otro programa, donde pudo copiar algo.
            window.Activated += (_, _) => _ = (DataContext as PcScreenViewModel)?.Clipboard.OfferAsync();
        }
    }
}
