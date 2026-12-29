using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using RemoteDevices.Viewer.Services;

namespace RemoteDevices.Viewer.Views;

/// <summary>Archivos que se sueltan en cualquier parte de la ventana, para la vista que se esté mostrando.</summary>
/// <remarks>Una vista sola no recibe nada en sus huecos sin fondo, ni sobre la lista de al lado.</remarks>
internal sealed class FileDrop
{
    private readonly Control _view;
    private readonly Control _hint;
    private readonly Func<bool> _canTake;
    private readonly Action<IReadOnlyCollection<OutgoingFile>, bool> _take;

    private FileDrop(Control view, Control hint, Func<bool> canTake, Action<IReadOnlyCollection<OutgoingFile>, bool> take) =>
        (_view, _hint, _canTake, _take) = (view, hint, canTake, take);

    /// <param name="view">Ya dentro de una ventana.</param>
    /// <param name="hint">Se ve mientras se puede soltar.</param>
    /// <param name="canTake">Si hay a quién enviar.</param>
    /// <param name="take">Recibe los archivos, y si además había carpetas.</param>
    public static void Attach(Control view, Control hint, Func<bool> canTake, Action<IReadOnlyCollection<OutgoingFile>, bool> take)
    {
        var drop = new FileDrop(view, hint, canTake, take);
        TopLevel window = TopLevel.GetTopLevel(view)!;
        DragDrop.SetAllowDrop(window, true);
        window.AddHandler(DragDrop.DragEnterEvent, drop.OnOver);
        window.AddHandler(DragDrop.DragOverEvent, drop.OnOver);
        window.AddHandler(DragDrop.DragLeaveEvent, drop.OnLeave);
        window.AddHandler(DragDrop.DropEvent, drop.OnDrop);
    }

    private void OnOver(object? sender, DragEventArgs e)
    {
        bool accepted = _view.IsEffectivelyVisible && _canTake() && e.DataTransfer.Contains(DataFormat.File);
        _hint.IsVisible = accepted;
        e.DragEffects = accepted ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = accepted; // si no, puede que lo quiera la otra vista
    }

    private void OnLeave(object? sender, DragEventArgs e) => _hint.IsVisible = false;

    private void OnDrop(object? sender, DragEventArgs e)
    {
        _hint.IsVisible = false;
        if (_view.IsEffectivelyVisible && _canTake())
        {
            IStorageItem[] items = e.DataTransfer.TryGetFiles() ?? [];
            _take([.. items.OfType<IStorageFile>().Select(OutgoingFile.From)], items.OfType<IStorageFolder>().Any());
            e.Handled = true;
        }
    }
}
