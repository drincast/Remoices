using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Extensions.Logging;
using Remoices.Agent.Core;
using Remoices.Agent.Core.Clipboard;
using Remoices.Agent.Core.Files;
using Remoices.Agent.Core.Input;
using Remoices.Agent.Core.Screen;
using Remoices.Agent.Linux;
using Remoices.Agent.Linux.Ui;
using Remoices.Agent.Windows.Clipboard;
using Remoices.Agent.Windows.Input;
using Remoices.Agent.Windows.Screen;
using Remoices.Agent.Windows.Ui;
using Remoices.Core;
using Remoices.Core.Logging;
using Remoices.Core.Platform;
using Remoices.Link.Files;
using Remoices.Link.Identity;
using Remoices.Link.Pairing;

namespace Remoices.Agent;

/// <summary>
/// Agente: el programa que se abre en el PC que se va a controlar. No se instala, no arranca con el sistema, no toca el
/// cortafuegos y no pide permisos de administrador.
/// </summary>
internal static class Program
{
    [STAThread]
    [SupportedOSPlatform("windows")]
    [SupportedOSPlatform("linux")]
    public static int Main(string[] args)
    {
        if (Arguments.Parse(args) is not { } arguments)
        {
            ShowProblem(Arguments.Usage);
            return 2;
        }

        AgentPaths paths = AgentPaths.In(arguments.Folder ?? AppPaths.ForCurrentUser().Root);
        using var logs = new FileLoggerProvider(paths.Logs);
        ILogger log = logs.CreateLogger("Agent");
        AppDomain.CurrentDomain.UnhandledException += (_, e) => log.LogCritical(e.ExceptionObject as Exception, "Error no controlado");
        log.LogInformation("{Name} agente {Version} en {System}", ProductInfo.Name, ProductInfo.Version, Environment.OSVersion);
        try
        {
            Run(arguments, paths, log);
            return 0;
        }
        catch (Exception error)
        {
            log.LogError(error, "El agente no pudo empezar");
            ShowProblem(error is SocketException { SocketErrorCode: SocketError.AddressAlreadyInUse }
                ? AgentText.PortBusy(arguments.Port)
                : AgentText.Failed(error.Message));
            return 1;
        }
    }

    [SupportedOSPlatform("windows")]
    [SupportedOSPlatform("linux")]
    private static void Run(Arguments arguments, AgentPaths paths, ILogger log)
    {
        var peers = new PeerStore(paths.Peers);
        var history = new ConnectionHistory(paths.History, TimeProvider.System);
        var files = new AgentFiles(ReceivedFolder.ForCurrentUser(), peers, history, log);
        using IAgentWindow window = OperatingSystem.IsWindows() ? new Win32AgentWindow() : new GtkAgentWindow();
        var options = new AgentHostOptions
        {
            Name = PeerName.Mine,
            Identity = MachineIdentity.LoadOrCreate(paths.Identity),
            Peers = peers,
            History = history,
            Pairing = new PairingWindow(TimeProvider.System),
            Notice = window,
            Log = log,
            Port = arguments.Port,
            Features = [.. Features(paths, log), files.Open],
        };
        using var host = new AgentHost(options);
        SpareMemory.ReturnWhenAlone(host);
        host.Start();
        using var presenter = new AgentPresenter(options, host, window, files, LocalAddresses.Find);
        using PosixSignalRegistration terminate = PosixSignalRegistration.Create(PosixSignal.SIGTERM, Stop);
        using PosixSignalRegistration interrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, Stop);
        window.Run(presenter);

        void Stop(PosixSignalContext signal)
        {
            signal.Cancel = true;
            window.Close();
        }
    }

    [SupportedOSPlatform("windows")]
    [SupportedOSPlatform("linux")]
    private static IReadOnlyList<AgentFeatureFactory> Features(AgentPaths paths, ILogger log)
    {
        if (!OperatingSystem.IsWindows())
        {
            return LinuxDesktop.Features(paths, log);
        }

        var screens = new WindowsScreens(log);
        var clipboard = new WindowsClipboard();
        return
        [
            session => new ScreenFeature(session, screens, log),
            session => new InputFeature(session, new WindowsInput(), log),
            session => new ClipboardFeature(session, clipboard, log),
        ];
    }

    [SupportedOSPlatform("windows")]
    [SupportedOSPlatform("linux")]
    private static void ShowProblem(string text)
    {
        if (OperatingSystem.IsWindows())
        {
            Win32AgentWindow.ShowProblem(text);
        }
        else
        {
            GtkAgentWindow.ShowProblem(text);
        }
    }
}
