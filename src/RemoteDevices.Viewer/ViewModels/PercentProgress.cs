namespace RemoteDevices.Viewer.ViewModels;

/// <summary>Convierte bytes en un porcentaje para la ventana, en el hilo donde se creó.</summary>
/// <remarks>Avisa una vez por cada uno por ciento: con un aviso por bloque la ventana iría a saltos.</remarks>
internal sealed class PercentProgress(long length, Action<int> show) : IProgress<long>
{
    private readonly IProgress<int> _shown = new Progress<int>(show);
    private int _last;

    public void Report(long value)
    {
        int percent = (int)(value * 100.0 / Math.Max(1, length));
        if (percent > _last)
        {
            _last = percent;
            _shown.Report(percent);
        }
    }
}
