using Avalonia.Controls;
using Avalonia.Input.Platform;

namespace RemoteDevices.Viewer.Services;

/// <summary>El texto copiado en el PC. Se usa desde el hilo de la ventana.</summary>
public interface IPcClipboard
{
    /// <summary>Null si no hay texto copiado, por ejemplo si es una imagen.</summary>
    Task<string?> ReadAsync();

    Task WriteAsync(string text);
}

/// <summary>Si otro programa tiene ocupado el portapapeles, no pasa nada: la persona vuelve a copiar.</summary>
public sealed class PcClipboard(Func<TopLevel?> window) : IPcClipboard
{
    public async Task<string?> ReadAsync()
    {
        try
        {
            return window()?.Clipboard is { } clipboard ? await clipboard.TryGetTextAsync() : null;
        }
        catch (Exception error) when (IsBusy(error))
        {
            return null;
        }
    }

    public async Task WriteAsync(string text)
    {
        try
        {
            if (window()?.Clipboard is { } clipboard)
            {
                await clipboard.SetTextAsync(text);
            }
        }
        catch (Exception error) when (IsBusy(error))
        {
            // Queda lo que hubiera antes.
        }
    }

    private static bool IsBusy(Exception error) =>
        error is System.Runtime.InteropServices.COMException or TimeoutException or InvalidOperationException or OperationCanceledException;
}
