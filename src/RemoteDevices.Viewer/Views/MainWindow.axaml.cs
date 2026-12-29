using System.ComponentModel;
using Avalonia.Controls;
using RemoteDevices.Viewer.ViewModels;

namespace RemoteDevices.Viewer.Views;

public sealed partial class MainWindow : Window
{
    private PcScreenViewModel? _pc;
    private WindowState _before;

    public MainWindow() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        _pc?.PropertyChanged -= OnPcChanged;
        _pc = (DataContext as MainWindowViewModel)?.PcScreen;
        _pc?.PropertyChanged += OnPcChanged;
    }

    private void OnPcChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(PcScreenViewModel.IsFullScreen))
        {
            return;
        }

        if (_pc!.IsFullScreen)
        {
            _before = WindowState;
            WindowState = WindowState.FullScreen;
        }
        else if (WindowState == WindowState.FullScreen)
        {
            WindowState = _before;
        }
    }
}
