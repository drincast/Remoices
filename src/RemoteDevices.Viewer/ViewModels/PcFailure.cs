using RemoteDevices.Link;
using RemoteDevices.Video;
using RemoteDevices.Viewer.Text;

namespace RemoteDevices.Viewer.ViewModels;

/// <summary>Traduce lo que puede fallar al hablar con otro PC.</summary>
internal static class PcFailure
{
    /// <summary>El problema en palabras de la persona, o nada si salió bien o lo canceló ella.</summary>
    public static async Task<string?> TryAsync(Func<Task> work)
    {
        try
        {
            await work();
            return null;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (LinkException error)
        {
            return UiText.PcFailed(error.Problem, error.Message);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or VideoException)
        {
            // La clave de este PC o la lista no se pudieron leer o guardar, o el video no se pudo mostrar.
            return UiText.PcFailed(LinkProblem.Protocol, error.Message);
        }
    }
}
