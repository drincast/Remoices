using System.Net.Sockets;
using RemoteDevices.Adb;
using RemoteDevices.Core.Media;
using RemoteDevices.Scrcpy.Control;

namespace RemoteDevices.Scrcpy;

/// <summary>El video de un móvil, en marcha. Al cerrarla, el programa del móvil termina y se borra.</summary>
public sealed class ScrcpySession : IVideoSource
{
    private static readonly TimeSpan _goodbye = TimeSpan.FromSeconds(1);

    private readonly VideoStreamReader _reader;
    private readonly TcpClient _connection;
    private readonly ScrcpyControl _control;
    private readonly ServerOutput _output;
    private readonly Func<Task> _removeForward;

    internal ScrcpySession(
        VideoCodec codec, string deviceName, TcpClient connection, ScrcpyAudio? audio, ScrcpyControl control, ServerOutput output,
        Func<Task> removeForward)
    {
        Codec = codec;
        DeviceName = deviceName;
        _connection = connection;
        Audio = audio;
        _control = control;
        _output = output;
        _removeForward = removeForward;
        _reader = new VideoStreamReader(connection.GetStream());
    }

    public VideoCodec Codec { get; }

    public string DeviceName { get; }

    /// <summary>El sonido del móvil, si se pidió. Hay que leerlo: si se llena, el móvil corta también el video.</summary>
    public ScrcpyAudio? Audio { get; }

    /// <summary>Para manejar el móvil.</summary>
    public IPhoneControl Control => _control;

    /// <summary>Se llama, fuera del hilo de la ventana, con cada texto que se copia en el móvil.</summary>
    public Action<string>? Copied
    {
        get => _control.Copied;
        set => _control.Copied = value;
    }

    /// <summary>Termina si el móvil no deja que lo manejen. Si todo va bien, no termina nunca.</summary>
    public Task InputBlocked => _output.InputBlocked;

    /// <summary>Error que dio el móvil, si dio alguno.</summary>
    public string? Problem => _output.FirstError;

    public ValueTask<VideoPacket?> ReadAsync(CancellationToken cancellation = default) => _reader.ReadAsync(cancellation);

    public async ValueTask DisposeAsync()
    {
        await _control.DisposeAsync().ConfigureAwait(false);
        Audio?.Dispose();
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
