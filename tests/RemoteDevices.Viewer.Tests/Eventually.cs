namespace RemoteDevices.Viewer.Tests;

internal static class Eventually
{
    /// <summary>Espera a que se cumpla algo que ocurre en otro hilo, y deja trabajar a la ventana mientras tanto.</summary>
    public static async Task TrueAsync(Func<bool> condition)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (!condition())
        {
            await Task.Delay(10, limit.Token);
        }
    }
}
