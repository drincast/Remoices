using System.Net.Sockets;
using RemoteDevices.Core.Media;
using RemoteDevices.Scrcpy;
using RemoteDevices.Scrcpy.Control;
using RemoteDevices.Video;
using RemoteDevices.Video.Sound;
using RemoteDevices.Viewer.Text;

namespace RemoteDevices.Viewer.Services;

/// <summary>A quién se entrega lo que va llegando del móvil. Los avisos llegan fuera del hilo de la ventana.</summary>
/// <param name="Pictures">Recibe las imágenes.</param>
/// <param name="Packets">Recibe el video y el sonido sin decodificar, para grabarlos.</param>
/// <param name="Meter">Lleva la cuenta de las imágenes.</param>
/// <param name="Started">El móvil ya se puede manejar.</param>
/// <param name="InputBlocked">El móvil se ve, pero no deja que lo manejen.</param>
/// <param name="SoundFailed">El móvil se ve, pero no se oye. Trae la razón.</param>
/// <param name="Copied">Se copió un texto en el móvil.</param>
public sealed record LiveTarget(
    IPictureSink Pictures,
    IPacketSink Packets,
    PlaybackMeter Meter,
    Action<IPhoneControl> Started,
    Action InputBlocked,
    Action<string> SoundFailed,
    Action<string> Copied);

public interface ILiveScreen
{
    /// <summary>Muestra la pantalla del móvil hasta que se cancele o el móvil deje de enviarla.</summary>
    /// <returns>El error que dio el móvil, si dio alguno.</returns>
    Task<string?> PlayAsync(string serial, ScrcpyOptions options, LiveTarget target, CancellationToken cancellation);
}

/// <summary>Une las partes: scrcpy trae el video y el sonido, FFmpeg los decodifica y SDL hace sonar el altavoz.</summary>
/// <param name="connector">Arranca scrcpy en el móvil.</param>
/// <param name="openSpeaker">Abre el altavoz del PC.</param>
public sealed class LiveScreen(ScrcpyConnector connector, Func<ISoundOutput> openSpeaker) : ILiveScreen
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
            using var ended = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            Task sound = Task.Run(() => PlaySoundAsync(session.Audio, target, ended.Token), CancellationToken.None);
            try
            {
                await VideoPlayer.PlayAsync(session, target.Pictures, target.Meter, target.Packets, cancellation).ConfigureAwait(false);
                return session.Problem;
            }
            finally
            {
                await ended.CancelAsync().ConfigureAwait(false);
                await sound.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }
    }

    /// <summary>Sin sonido el video sigue.</summary>
    private async Task PlaySoundAsync(ScrcpyAudio? audio, LiveTarget target, CancellationToken cancellation)
    {
        if (audio is null)
        {
            return;
        }

        try
        {
            await SoundPlayer.PlayAsync(audio, openSpeaker, target.SoundFailed, target.Packets, cancellation).ConfigureAwait(false);
            if (audio.IsRejected)
            {
                target.SoundFailed(UiText.SoundRejected);
            }
        }
        catch (Exception error) when (error is IOException or SocketException or InvalidDataException)
        {
            // Se cerró la conexión. Si fue el móvil, el video también termina y ya dice por qué.
        }
    }
}
