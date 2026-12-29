using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Microsoft.Extensions.Logging.Abstractions;
using RemoteDevices.Agent.Core;
using RemoteDevices.Agent.Core.Input;
using RemoteDevices.Agent.Core.Screen;
using RemoteDevices.Agent.Tests;
using RemoteDevices.Link.Messages;
using RemoteDevices.Link.Messages.Input;
using RemoteDevices.Link.Transport;
using RemoteDevices.Viewer.Text;
using RemoteDevices.Viewer.ViewModels;
using RemoteDevices.Viewer.Views;

namespace RemoteDevices.Viewer.Tests;

/// <summary>
/// La ventana del visor cuando al otro lado hay un móvil. Ese móvil es inventado: dice que lo es y rechaza lo que un móvil no
/// entiende. El de verdad, en Kotlin, se prueba contra este visor en android/phone.
/// </summary>
public sealed class PhoneScreenTests : IDisposable
{
    private readonly StubInput _device = new() { State = InputState.ViewOnly };
    private readonly PhoneButtons _buttons = new();
    private readonly PcSharing _sharing = new();
    private readonly AgentFixture _agent;

    public PhoneScreenTests() => _agent = new AgentFixture(
        session =>
        {
            session.Post(MessageType.DeviceKind, new DeviceKindTold(DeviceKind.Phone).Write());
            return _buttons;
        },
        session => new ScreenFeature(session, new StubScreens(), NullLogger.Instance),
        session => new InputFeature(session, _device, NullLogger.Instance));

    public void Dispose() => _agent.Dispose();

    [AvaloniaFact]
    public async Task Offers_the_buttons_of_a_phone_and_shares_nothing_else()
    {
        _sharing.Clipboard.Text = "secreto";
        var view = _sharing.For(_agent.Viewer, new PcViewModel(await _agent.PairAsync()));
        var window = new Window { Width = 800, Height = 700, Content = new PcScreenView { DataContext = view } };
        window.Show();
        view.ToggleCommand.Execute(null);
        await Eventually.TrueAsync(() => view.Picture.HasPicture);

        Assert.True(view.Picture.IsPhone);
        Assert.False(view.Transfers.CanSend);
        Assert.False(Named<Button>(window, "PcSend").IsVisible);
        Assert.False(Named<CheckBox>(window, "PcShareClipboard").IsVisible);
        await Eventually.TrueAsync(() => view.Picture.InputProblem == UiText.PcInputState(InputState.ViewOnly, isPhone: true));

        // Compartir el portapapeles aquí cortaría la conexión: ese móvil no lo entiende.
        await view.Clipboard.OfferAsync();
        ItemsControl shortcuts = Named<ItemsControl>(window, "PcShortcuts");
        Button[] buttons = [.. shortcuts.GetVisualDescendants().OfType<Button>()];
        Assert.Equal([UiText.Back, UiText.Home, UiText.Recents], buttons.Select(button => button.Content));
        foreach (Button button in buttons)
        {
            button.Command!.Execute(button.CommandParameter);
        }

        await Eventually.TrueAsync(() => _buttons.Pressed.Count == 3);
        Assert.Equal([RemoteKey.PhoneBack, RemoteKey.PhoneHome, RemoteKey.PhoneRecents], _buttons.Pressed);
        Assert.True(view.IsOn);
        view.ToggleCommand.Execute(null);
        await Eventually.TrueAsync(() => !view.IsOn && view.Picture.Input is null);
        window.Close();
    }

    private static T Named<T>(Window window, string name)
        where T : Control => window.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);

    private sealed class PhoneButtons : IAgentFeature
    {
        public List<RemoteKey> Pressed { get; } = [];

        public bool Handle(Message message)
        {
            if (message.Type != MessageType.Key)
            {
                return false;
            }

            var change = KeyChange.Read(message);
            if (change.IsDown)
            {
                Pressed.Add(change.Key);
            }

            return true;
        }

        public void Dispose()
        {
        }
    }
}
