using System.Net.Sockets;
using RemoteDevices.Adb;
using RemoteDevices.Core.Media;

namespace RemoteDevices.Scrcpy;

/// <summary>El video de un móvil, en marcha. Al cerrarla, el programa del móvil termina y se borra.</summary>
public sealed class ScrcpySession : IVideoSource
{
    private static readonly TimeSpan _goodbye = TimeSpan.FromSeconds(1);

    private readonly VideoStreamReader _reader;
    private readonly TcpClient _connection;
    private readonly ServerOutput _output;
    private readonly Func<Task> _removeForward;

    internal ScrcpySession(
        VideoCodec codec, string deviceName, TcpClient connection, ServerOutput output, Func<Task> removeForward)
    {
        Codec = codec;
        DeviceName = deviceName;
        _connection = connection;
        _output = output;
        _removeForward = removeForward;
        _reader = new VideoStreamReader(connection.GetStream());
    }

    public VideoCodec Codec { get; }

    public string DeviceName { get; }

    /// <summary>Error que dio el móvil, si dio alguno.</summary>
    public string? Problem => _output.FirstError;

    public ValueTask<VideoPacket?> ReadAsync(CancellationToken cancellation = default) => _reader.ReadAsync(cancellation);

    public async ValueTask DisposeAsync()
    {
        _connection.Dispose();
        await CloseAsync(_output, _removeForward).ConfigureAwait(false);
    }

    /// <summary>Da un momento al programa del móvil para terminar solo; así borra su archivo.</summary>
    internal static async Task CloseAsync(ServerOutput output, Func<Task> removeForward)
    {
        await output.Finished.WaitAsync(_goodbye).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        await output.DisposeAsync().ConfigureAwait(false);
        try
        {
            await removeForward().ConfigureAwait(false);
        }
        catch (Exception error) when (error is AdbException or IOException or SocketException)
        {
            // El móvil ya no está: adb quitó el puerto por su cuenta.
        }
    }
}
