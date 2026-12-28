using System.Buffers.Binary;
using RemoteDevices.Adb;

namespace RemoteDevices.Android.Screen;

public interface IScreenshotService
{
    /// <summary>Devuelve la pantalla actual del móvil, en su tamaño real, como archivo PNG.</summary>
    Task<byte[]> CaptureAsync(string serial, CancellationToken cancellation = default);
}

/// <summary>Usa "screencap", que viene en todos los Android. No instala ni guarda nada en el móvil.</summary>
public sealed class ScreenshotService(IAdbClient adb, TimeSpan? timeout = null) : IScreenshotService
{
    // Los avisos de screencap se descartan: en algunos móviles se mezclan con la imagen y la dañan.
    private const string Command = "screencap -p 2>/dev/null";
    private readonly TimeSpan _timeout = timeout ?? TimeSpan.FromSeconds(20);

    private static ReadOnlySpan<byte> Signature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    public async Task<byte[]> CaptureAsync(string serial, CancellationToken cancellation = default)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        limit.CancelAfter(_timeout);
        var image = new MemoryStream();
        try
        {
            Stream output = await adb.ExecuteAsync(serial, Command, limit.Token).ConfigureAwait(false);
            await using (output.ConfigureAwait(false))
            {
                await output.CopyToAsync(image, limit.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            throw new AdbException("El móvil tardó demasiado en enviar la imagen.");
        }

        byte[] png = image.ToArray();
        return IsComplete(png) ? png : throw new AdbException("El móvil no envió una imagen completa.");
    }

    /// <summary>Un PNG completo empieza por su firma y termina con el bloque IEND, vacío.</summary>
    private static bool IsComplete(ReadOnlySpan<byte> png) =>
        png.Length > 20
        && png.StartsWith(Signature)
        && BinaryPrimitives.ReadUInt32BigEndian(png[^12..]) == 0
        && png[^8..^4].SequenceEqual("IEND"u8);
}
