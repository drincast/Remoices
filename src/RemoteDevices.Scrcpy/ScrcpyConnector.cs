using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Logging;
using RemoteDevices.Adb;
using RemoteDevices.Core.Media;
using RemoteDevices.Scrcpy.Control;

namespace RemoteDevices.Scrcpy;

/// <summary>Arranca scrcpy en el móvil y abre sus conexiones: video, sonido y control, en ese orden.</summary>
public sealed class ScrcpyConnector(IAdbClient adb, ILogger log, string? serverFile = null)
{
    private const int NameSize = 64;
    private const int Attempts = 100;
    private static readonly TimeSpan _betweenAttempts = TimeSpan.FromMilliseconds(100);
    private readonly string _serverFile = serverFile ?? ScrcpyServer.DefaultFile;

    public async Task<ScrcpySession> StartAsync(string serial, ScrcpyOptions options, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        FileStream server = File.OpenRead(_serverFile);
        await using (server.ConfigureAwait(false))
        {
            await adb.PushAsync(serial, server, ScrcpyServer.RemotePath, cancellation).ConfigureAwait(false);
        }

        // Un número distinto por sesión permite ver el mismo móvil dos veces sin que choquen.
        int session = Random.Shared.Next();
        int port = await adb.ForwardAsync(serial, ScrcpyServer.SocketName(session), cancellation).ConfigureAwait(false);
        Task RemoveForward() => adb.RemoveForwardAsync(serial, port, CancellationToken.None);
        ServerOutput? output = null;
        TcpClient? connection = null;
        ScrcpyAudio? audio = null;
        ScrcpyControl? control = null;
        try
        {
            string command = ScrcpyServer.StartCommand(session, options);
            output = new ServerOutput(await adb.ExecuteAsync(serial, command, cancellation).ConfigureAwait(false), log);
            connection = await ConnectAsync(port, output, cancellation).ConfigureAwait(false);
            audio = options.Sound ? new ScrcpyAudio(await OpenAsync(port, cancellation).ConfigureAwait(false)) : null;
            control = new ScrcpyControl(await OpenAsync(port, cancellation).ConfigureAwait(false));
            (VideoCodec codec, string name) = await ReadGreetingAsync(connection.GetStream(), output, cancellation).ConfigureAwait(false);
            log.LogInformation("Video de {Name} en {Codec}", name, codec);
            return new ScrcpySession(codec, name, connection, audio, control, output, RemoveForward);
        }
        catch
        {
            if (control is not null)
            {
                await control.DisposeAsync().ConfigureAwait(false);
            }

            audio?.Dispose();
            connection?.Dispose();
            await ScrcpySession.CloseAsync(output ?? new ServerOutput(Stream.Null, log), RemoveForward).ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>
    /// Insiste hasta que el programa del móvil escuche. adb acepta la conexión aunque todavía no haya nadie
    /// al otro lado, así que solo cuenta como buena cuando llega el primer byte.
    /// </summary>
    private static async Task<TcpClient> ConnectAsync(int port, ServerOutput output, CancellationToken cancellation)
    {
        byte[] first = new byte[1];
        for (int attempt = 0; attempt < Attempts && !output.Finished.IsCompleted; attempt++)
        {
            var client = new TcpClient();
            try
            {
                await client.ConnectAsync(IPAddress.Loopback, port, cancellation).ConfigureAwait(false);
                if (await client.GetStream().ReadAsync(first, cancellation).ConfigureAwait(false) == 1)
                {
                    return client;
                }
            }
            catch (Exception error) when (error is IOException or SocketException)
            {
                // Todavía no.
            }
            catch
            {
                client.Dispose();
                throw;
            }

            client.Dispose();
            await Task.Delay(_betweenAttempts, cancellation).ConfigureAwait(false);
        }

        throw new ScrcpyException(output.Problem ?? "El móvil no empezó a enviar la pantalla.");
    }

    /// <summary>El móvil ya está escuchando: esta conexión no necesita insistir.</summary>
    private static async Task<TcpClient> OpenAsync(int port, CancellationToken cancellation)
    {
        var client = new TcpClient();
        try
        {
            await client.ConnectAsync(IPAddress.Loopback, port, cancellation).ConfigureAwait(false);
            return client;
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    private static async Task<(VideoCodec Codec, string Name)> ReadGreetingAsync(
        NetworkStream stream, ServerOutput output, CancellationToken cancellation)
    {
        byte[] greeting = new byte[NameSize + sizeof(uint)];
        if (await stream.ReadAtLeastAsync(greeting, greeting.Length, throwOnEndOfStream: false, cancellation).ConfigureAwait(false)
            < greeting.Length)
        {
            throw await ExplainAsync(output, "El móvil cerró la conexión al empezar.").ConfigureAwait(false);
        }

        // El identificador del formato son cuatro letras: "h264", "h265" o "\0av1".
        VideoCodec? codec = BinaryPrimitives.ReadUInt32BigEndian(greeting.AsSpan(NameSize)) switch
        {
            0x68323634 => VideoCodec.H264,
            0x68323635 => VideoCodec.H265,
            0x00617631 => VideoCodec.Av1,
            _ => null,
        };
        return codec is { } known
            ? (known, Encoding.UTF8.GetString(greeting, 0, NameSize).TrimEnd('\0'))
            : throw await ExplainAsync(output, "El móvil no pudo preparar el video.").ConfigureAwait(false);
    }

    /// <summary>El motivo de un fallo llega por otro camino que el video, y puede tardar un poco más.</summary>
    private static async Task<ScrcpyException> ExplainAsync(ServerOutput output, string otherwise)
    {
        await output.Finished.WaitAsync(TimeSpan.FromSeconds(1)).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        return new ScrcpyException(output.Problem ?? otherwise);
    }
}
