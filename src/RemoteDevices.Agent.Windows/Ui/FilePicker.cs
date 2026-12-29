using RemoteDevices.Agent.Core;
using RemoteDevices.Agent.Windows.Native;

namespace RemoteDevices.Agent.Windows.Ui;

/// <summary>Pregunta qué archivo enviar, con la ventana de siempre de Windows.</summary>
internal static unsafe class FilePicker
{
    private const int LongestPath = 32 * 1024;

    /// <summary>Atiende las demás ventanas mientras espera.</summary>
    /// <returns>Null si la persona se arrepintió.</returns>
    public static string? Ask()
    {
        char[] path = new char[LongestPath];
        fixed (char* file = path)
        fixed (char* title = AgentText.PickFile)
        {
            var options = new FileDialogApi.OpenFileName
            {
                Size = (uint)sizeof(FileDialogApi.OpenFileName),
                File = file,
                MaximumFile = LongestPath,
                Title = title,
                Flags = FileDialogApi.Explorer | FileDialogApi.FileMustExist | FileDialogApi.PathMustExist
                    | FileDialogApi.HideReadOnly | FileDialogApi.KeepFolder,
            };
            return FileDialogApi.GetOpenFileName(&options) == 0 ? null : new string(file);
        }
    }
}
