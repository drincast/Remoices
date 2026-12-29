using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging;
using RemoteDevices.Agent.Core.Screen;
using RemoteDevices.Link.Identity;
using RemoteDevices.Link.Messages.Screen;

namespace RemoteDevices.Agent.Linux.Portal;

/// <summary>
/// El permiso que comparten la imagen, el ratón y el teclado de una conexión. Se pide una sola vez, cuando el visor quiere ver la
/// pantalla, y se devuelve cuando ya nadie lo usa.
/// </summary>
/// <param name="permissionFile">Donde se guarda lo que da el escritorio para no volver a preguntar.</param>
/// <param name="log">Registro. Lo que da el escritorio no va nunca ahí.</param>
/// <param name="address">Bus de la sesión, o null para el de siempre.</param>
[SuppressMessage("Design", "CA1001", Justification = "Vive lo mismo que el agente, y lo que abre se cierra cuando se va el último que lo usa.")]
internal sealed class WaylandDesktop(string permissionFile, ILogger log, string? address = null)
{
    // Si contesta antes es que se acordaba, y no hay que decirle a nadie que acepte nada.
    private static readonly TimeSpan ProbablyAsking = TimeSpan.FromMilliseconds(700);

    private readonly Lock _gate = new();
    private Task<PortalSession>? _opening;
    private CancellationTokenSource _stop = new();
    private int _users;

    /// <summary>Acaba de haber permiso.</summary>
    public event Action<PortalSession>? Opened;

    /// <summary>La sesión, si ya hay permiso.</summary>
    public PortalSession? Session
    {
        get
        {
            Task<PortalSession>? opening = _opening;
            return opening is { IsCompletedSuccessfully: true } && opening.Result is { IsStale: false, Closed.IsCancellationRequested: false } ? opening.Result : null;
        }
    }

    /// <summary>Mientras quede alguien, el permiso sigue. Así, cambiar de pantalla o de calidad no vuelve a preguntar.</summary>
    public IDisposable Use()
    {
        lock (_gate)
        {
            _users++;
        }

        return new User(this);
    }

    /// <summary>Espera el permiso. Dejar de esperar no quita la pregunta: puede que otro la siga esperando.</summary>
    /// <exception cref="ScreenUnavailableException">Se dijo que no, o este escritorio no puede.</exception>
    public PortalSession Open(Action<ScreenState> state, CancellationToken cancellation)
    {
        Task<PortalSession> opening;
        lock (_gate)
        {
            if (_opening is null or { IsFaulted: true } or { IsCanceled: true } || (_opening.IsCompletedSuccessfully && Session is null))
            {
                Forget(_opening);
                _opening = Task.Run(() => AskAsync(_stop.Token), CancellationToken.None);
            }

            opening = _opening;
        }

        try
        {
            if (!opening.Wait(ProbablyAsking, cancellation))
            {
                state(ScreenState.AskingPermission);
                opening.Wait(cancellation);
            }

            return opening.Result;
        }
        catch (AggregateException error) when (error.InnerException is PortalException portal)
        {
            throw new ScreenUnavailableException(portal.IsDenied ? ScreenState.Denied : ScreenState.Failed, portal.Message, portal);
        }
    }

    private async Task<PortalSession> AskAsync(CancellationToken stop)
    {
        PortalSession session = await PortalSession.OpenAsync(address, ReadPermission(), stop).ConfigureAwait(false);

        // Un permiso solo para ver no se guarda: en GNOME es fácil no fijarse en la opción de manejar, y no habría cómo volver a verla.
        WritePermission(session.CanControl || !session.CouldControl ? session.RestoreToken : null);

        // Quien para esto desde su escritorio espera que la próxima vez se le pregunte.
        session.Closed.Register(() => WritePermission(null));
        log.LogInformation(
            "El escritorio dejó ver {Count} pantallas. Se puede manejar: {CanControl}. Portapapeles: {HasClipboard}",
            session.Screens.Count,
            session.CanControl,
            session.Clipboard is not null);
        Opened?.Invoke(session);
        return session;
    }

    private string? ReadPermission()
    {
        try
        {
            return File.Exists(permissionFile) ? File.ReadAllText(permissionFile) : null;
        }
        catch (IOException error)
        {
            log.LogWarning(error, "No se pudo leer el permiso guardado");
            return null;
        }
    }

    private void WritePermission(string? token)
    {
        try
        {
            if (string.IsNullOrEmpty(token))
            {
                File.Delete(permissionFile);
            }
            else
            {
                PrivateFile.Write(permissionFile, System.Text.Encoding.UTF8.GetBytes(token));
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            log.LogWarning(error, "No se pudo guardar el permiso");
        }
    }

    private void Leave()
    {
        lock (_gate)
        {
            if (--_users == 0)
            {
                _stop.Cancel();
                _stop.Dispose();
                _stop = new CancellationTokenSource();
                Forget(_opening);
                _opening = null;
            }
        }
    }

    private static void Forget(Task<PortalSession>? opening) =>
        opening?.ContinueWith(
            static async done =>
            {
                if (done.IsCompletedSuccessfully)
                {
                    await done.Result.DisposeAsync().ConfigureAwait(false);
                }

                _ = done.Exception;
            },
            TaskScheduler.Default);

    private sealed class User(WaylandDesktop desktop) : IDisposable
    {
        private WaylandDesktop? _desktop = desktop;

        public void Dispose() => Interlocked.Exchange(ref _desktop, null)?.Leave();
    }
}
