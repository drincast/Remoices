using Avalonia;
using Avalonia.Controls;
using RemoteDevices.Viewer.ViewModels;

namespace RemoteDevices.Viewer.Views;

public sealed partial class ScreenView : UserControl
{
    public ScreenView() => InitializeComponent();

    private TransferViewModel? Transfers => (DataContext as ScreenViewModel)?.Transfers;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        FileDrop.Attach(this, DropHint, () => Transfers is { CanSend: true }, (files, hasFolders) => Transfers?.Send(files, hasFolders));
    }
}
