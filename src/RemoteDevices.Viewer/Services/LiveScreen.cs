using RemoteDevices.Scrcpy;
using RemoteDevices.Video;

namespace RemoteDevices.Viewer.Services;

public interface ILiveScreen
{
    /// <summary>Muestra la pantalla del móvil hasta que se cancele o el móvil deje de enviarla.</summary>
    /// <returns>El error que dio el móvil, si dio alguno.</returns>
    Task<string?> PlayAsync(
        string serial, ScrcpyOptions options, IPictureSink sink, PlaybackMeter meter, CancellationToken cancellation);
}

/// <summary>Une las dos mitades: scrcpy trae el video y FFmpeg lo decodifica.</summary>
public sealed class LiveScreen(ScrcpyConnector connector) : ILiveScreen
{
    public async Task<string?> PlayAsync(
        string serial, ScrcpyOptions options, IPictureSink sink, PlaybackMeter meter, CancellationToken cancellation)
    {
        ScrcpySession session = await connector.StartAsync(serial, options, cancellation).ConfigureAwait(false);
        await using (session.ConfigureAwait(false))
        {
            await VideoPlayer.PlayAsync(session, sink, meter, cancellation).ConfigureAwait(false);
            return session.Problem;
        }
    }
}
