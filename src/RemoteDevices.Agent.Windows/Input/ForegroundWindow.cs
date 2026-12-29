using RemoteDevices.Agent.Windows.Native;

namespace RemoteDevices.Agent.Windows.Input;

/// <summary>
/// Windows ignora, sin decirlo, lo que un programa normal mande a una ventana que corre como administrador. Aquí se
/// averigua si la activa es una de esas, para que el visor pueda explicarlo.
/// </summary>
internal static unsafe class ForegroundWindow
{
    private static readonly Lazy<uint?> Mine = new(() => LevelOf(InputApi.GetCurrentProcess()));

    public static bool IsOutOfReach()
    {
        InputApi.GetWindowThreadProcessId(InputApi.GetForegroundWindow(), out uint id);
        nint process = id == 0 ? 0 : InputApi.OpenProcess(InputApi.ProcessQueryLimited, 0, id);
        if (process == 0)
        {
            return false;
        }

        try
        {
            // Si Windows ni siquiera deja preguntar, es que está por encima.
            return Mine.Value is { } mine && (LevelOf(process) ?? uint.MaxValue) > mine;
        }
        finally
        {
            InputApi.CloseHandle(process);
        }
    }

    /// <summary>Nivel de confianza que Windows le da a un proceso: más alto si es de administrador.</summary>
    private static uint? LevelOf(nint process)
    {
        if (InputApi.OpenProcessToken(process, InputApi.TokenQuery, out nint token) == 0)
        {
            return null;
        }

        try
        {
            // TOKEN_MANDATORY_LABEL: un puntero al identificador, sus marcas, y detrás el identificador.
            const int Size = 128;
            nint* label = stackalloc nint[Size / sizeof(nint)];
            if (InputApi.GetTokenInformation(token, InputApi.TokenIntegrityLevel, label, Size, out _) == 0)
            {
                return null;
            }

            nint sid = label[0];
            return *InputApi.GetSidSubAuthority(sid, (uint)(*InputApi.GetSidSubAuthorityCount(sid) - 1));
        }
        finally
        {
            InputApi.CloseHandle(token);
        }
    }
}
