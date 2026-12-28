using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using RemoteDevices.Viewer.Services;
using RemoteDevices.Viewer.ViewModels;

namespace RemoteDevices.Viewer.Views;

public sealed partial class ScreenView : UserControl
{
    public ScreenView()
    {
        InitializeComponent();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        // En la ventana entera: esta vista no recibe nada en sus huecos sin fondo, ni sobre la lista de móviles.
        TopLevel window = TopLevel.GetTopLevel(this)!;
        DragDrop.SetAllowDrop(window, true);
        window.AddHandler(DragDrop.DragEnterEvent, OnDragOver);
        window.AddHandler(DragDrop.DragOverEvent, OnDragOver);
        window.AddHandler(DragDrop.DragLeaveEvent, OnDragLeave);
        window.AddHandler(DragDrop.DropEvent, OnDrop);
    }

    private TransferViewModel? Transfers => (DataContext as ScreenViewModel)?.Transfers;

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        bool accepted = Transfers is { CanSend: true } && e.DataTransfer.Contains(DataFormat.File);
        e.DragEffects = accepted ? DragDropEffects.Copy : DragDropEffects.None;
        DropHint.IsVisible = accepted;
        e.Handled = true;
    }

    private void OnDragLeave(object? sender, DragEventArgs e) => DropHint.IsVisible = false;

    private void OnDrop(object? sender, DragEventArgs e)
    {
        DropHint.IsVisible = false;
        IStorageItem[] items = e.DataTransfer.TryGetFiles() ?? [];
        Transfers?.Send([.. items.OfType<IStorageFile>().Select(OutgoingFile.From)], items.OfType<IStorageFolder>().Any());
        e.Handled = true;
    }
}
