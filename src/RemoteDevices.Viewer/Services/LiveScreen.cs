using RemoteDevices.Scrcpy;
using RemoteDevices.Scrcpy.Control;
using RemoteDevices.Video;

namespace RemoteDevices.Viewer.Services;

/// <summary>A quién se entrega lo que va llegando del móvil. Los avisos llegan fuera del hilo de la ventana.</summary>
/// <param name="Pictures">Recibe las imágenes.</param>
/// <param name="Meter">Lleva la cuenta de las imágenes.</param>
/// <param name="Started">El móvil ya se puede manejar.</param>
/// <param name="InputBlocked">El móvil se ve, pero no deja que lo manejen.</param>
/// <param name="Copied">Se copió un texto en el móvil.</param>
public sealed record LiveTarget(
    IPictureSink Pictures, PlaybackMeter Meter, Action<IPhoneControl> Started, Action InputBlocked, Action<string> Copied);

public interface ILiveScreen
{
    /// <summary>Muestra la pantalla del móvil hasta que se cancele o el móvil deje de enviarla.</summary>
    /// <returns>El error que dio el móvil, si dio alguno.</returns>
    Task<string?> PlayAsync(string serial, ScrcpyOptions options, LiveTarget target, CancellationToken cancellation);
}

/// <summary>Une las dos mitades: scrcpy trae el video y FFmpeg lo decodifica.</summary>
public sealed class LiveScreen(ScrcpyConnector connector) : ILiveScreen
{
    public async Task<string?> PlayAsync(string serial, ScrcpyOptions options, LiveTarget target, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(target);
        ScrcpySession session = await connector.StartAsync(serial, options, cancellation).ConfigureAwait(false);
        await using (session.ConfigureAwait(false))
        {
            session.Copied = target.Copied;
            target.Started(session.Control);
            _ = session.InputBlocked.ContinueWith(
                _ => target.InputBlocked(), cancellation, TaskContinuationOptions.OnlyOnRanToCompletion, TaskScheduler.Default);
            await VideoPlayer.PlayAsync(session, target.Pictures, target.Meter, cancellation).ConfigureAwait(false);
            return session.Problem;
        }
    }
}
