using System.Collections.Concurrent;
using Microsoft.Extensions.Logging.Abstractions;
using RemoteDevices.Agent.Core.Input;
using RemoteDevices.Link.Messages.Input;
using RemoteDevices.Pc;

namespace RemoteDevices.Agent.Tests;

/// <summary>Del visor al ratón y al teclado del agente, por la red local.</summary>
public sealed class InputFeatureTests : IDisposable
{
    private readonly StubInput _device = new();
    private readonly AgentFixture _agent;
    private readonly ConcurrentQueue<InputState> _states = [];

    public InputFeatureTests() => _agent = new AgentFixture(session => new InputFeature(session, _device, NullLogger.Instance));

    public void Dispose() => _agent.Dispose();

    [Fact]
    public async Task Clicks_where_the_pointer_is()
    {
        using PcConnection connection = await ConnectAsync();

        connection.Input.Press(PointerButton.Left, isDown: true, 0.5, 0.25, HeldKeys.None);
        connection.Input.Press(PointerButton.Left, isDown: false, 2, -1, HeldKeys.None); // fuera: se queda en el borde

        await DoneAsync(":(50,25) +Left :(100,0) -Left");
    }

    [Fact]
    public async Task A_computer_has_no_phone_buttons()
    {
        using PcConnection connection = await ConnectAsync();

        connection.Input.Tap(RemoteKey.PhoneHome, HeldKeys.None);
        connection.Input.Tap(RemoteKey.Enter, HeldKeys.None);

        await DoneAsync("+Enter -Enter");
    }

    [Fact]
    public async Task Sends_only_the_last_of_many_moves_but_never_loses_it()
    {
        using PcConnection connection = await ConnectAsync();

        for (int step = 0; step <= 1000; step++)
        {
            connection.Input.Move(step / 1000.0, 0, HeldKeys.None);
        }

        await AgentFixture.EventuallyAsync(() => _device.Done.EndsWith(":(100,0)", StringComparison.Ordinal));
        Assert.InRange(_device.Done.Split(' ').Length, 1, 100);
    }

    [Fact]
    public async Task A_key_waits_for_the_move_before_it_and_a_click_replaces_it()
    {
        using PcConnection connection = await ConnectAsync();

        connection.Input.Move(0, 0, HeldKeys.None);
        connection.Input.Move(0.1, 0, HeldKeys.None);
        connection.Input.Press(RemoteKey.Enter, isDown: true, HeldKeys.None);
        connection.Input.Press(RemoteKey.Enter, isDown: false, HeldKeys.None);
        connection.Input.Move(0.2, 0, HeldKeys.None);
        connection.Input.Move(0.3, 0, HeldKeys.None);
        connection.Input.Turn(0, 1, 0.4, 0, HeldKeys.None);
        await Task.Delay(50, TestContext.Current.CancellationToken);

        await AgentFixture.EventuallyAsync(() => _device.Done.EndsWith("wheel(0,120)", StringComparison.Ordinal));
        Assert.Contains(":(10,0) +Enter -Enter", _device.Done, StringComparison.Ordinal);
        Assert.DoesNotContain(":(30,0) wheel", _device.Done, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Lets_go_of_a_key_when_the_viewer_goes_quiet()
    {
        using var agent = new AgentFixture(session =>
            new InputFeature(session, _device, NullLogger.Instance, silenceLimit: TimeSpan.FromMilliseconds(200)));
        using PcConnection connection = await agent.ConnectAsync();

        connection.Input.Press(RemoteKey.Delete, isDown: true, HeldKeys.Control);
        await DoneAsync("+ControlLeft +Delete -Delete");

        // Si el visor seguía ahí, la siguiente repetición la vuelve a apretar.
        connection.Input.Press(RemoteKey.Delete, isDown: true, HeldKeys.Control);
        await AgentFixture.EventuallyAsync(() => _device.Done.EndsWith("+Delete -Delete +Delete -Delete", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Holds_and_lets_go_of_the_keys_that_come_with_each_message()
    {
        using PcConnection connection = await ConnectAsync();

        // El visor nunca avisó de que se apretó Ctrl, por ejemplo porque se apretó en otra ventana.
        connection.Input.Press('c', isDown: true, HeldKeys.Control);
        connection.Input.Press('c', isDown: false, HeldKeys.Control);
        connection.Input.Press(RemoteKey.Left, isDown: true, HeldKeys.Shift);
        connection.Input.Press(RemoteKey.Left, isDown: false, HeldKeys.None);

        await DoneAsync("+ControlLeft +c -c -ControlLeft +ShiftLeft +Left -ShiftLeft -Left");
    }

    [Fact]
    public async Task A_key_that_repeats_goes_down_many_times_and_up_once()
    {
        using PcConnection connection = await ConnectAsync();

        connection.Input.Press(RemoteKey.ControlRight, isDown: true, HeldKeys.None);
        connection.Input.Press(RemoteKey.ControlRight, isDown: true, HeldKeys.Control);
        connection.Input.Press(RemoteKey.ControlRight, isDown: false, HeldKeys.Control);
        connection.Input.Press(RemoteKey.ControlRight, isDown: false, HeldKeys.None);
        connection.Input.Press(RemoteKey.F5, isDown: false, HeldKeys.None); // nunca bajó

        connection.Input.Type("fin");
        await DoneAsync("+ControlRight +ControlRight -ControlRight «fin»");
    }

    [Fact]
    public async Task Text_never_turns_into_a_shortcut()
    {
        using PcConnection connection = await ConnectAsync();

        connection.Input.Press(RemoteKey.ControlLeft, isDown: true, HeldKeys.None);
        connection.Input.Type("a\n@€");

        await DoneAsync("+ControlLeft -ControlLeft «a@€»");
    }

    [Fact]
    public async Task Long_text_arrives_whole_and_without_breaking_an_emoji()
    {
        using PcConnection connection = await ConnectAsync();
        string text = "x" + string.Concat(Enumerable.Repeat("😀", 400));

        connection.Input.Type(text);

        await AgentFixture.EventuallyAsync(() => _device.Done.Replace("» «", string.Empty, StringComparison.Ordinal) == $"«{text}»");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Nothing_stays_pressed_when_the_viewer_leaves(bool cut)
    {
        PcConnection connection = await ConnectAsync();
        connection.Input.Press(PointerButton.Right, isDown: true, 0, 0, HeldKeys.None);
        connection.Input.Press(RemoteKey.Delete, isDown: true, HeldKeys.Alt);
        await DoneAsync(":(0,0) +Right +AltLeft +Delete");
        _device.Clear();

        if (cut)
        {
            connection.Dispose();
        }
        else
        {
            connection.Input.Release();
        }

        await DoneAsync("-Delete -AltLeft -Right");
        connection.Dispose();
    }

    [Fact]
    public async Task A_combination_leaves_nothing_pressed()
    {
        using PcConnection connection = await ConnectAsync();

        connection.Input.Tap(RemoteKey.Escape, HeldKeys.Control | HeldKeys.Shift);

        await DoneAsync("+ControlLeft +ShiftLeft +Escape -Escape -ControlLeft -ShiftLeft");
    }

    [Fact]
    public async Task A_viewer_that_presses_everything_cannot_grow_the_list()
    {
        using PcConnection connection = await ConnectAsync();

        for (char character = '!'; character < '!' + 60; character++)
        {
            connection.Input.Press(character, isDown: true, HeldKeys.None);
        }

        connection.Input.Release();
        await AgentFixture.EventuallyAsync(() => _device.Done.EndsWith("-0", StringComparison.Ordinal));
        Assert.Equal(32, _device.Done.Split(' ').Length);
    }

    [Fact]
    public async Task Says_when_the_other_pc_does_not_obey()
    {
        using PcConnection connection = await ConnectAsync();

        _device.Refuses = true;
        connection.Input.Press(RemoteKey.Enter, isDown: true, HeldKeys.None);
        await AgentFixture.EventuallyAsync(() => _states.Contains(InputState.Refused));

        _device.Refuses = false;
        _device.State = InputState.Elevated;
        await AgentFixture.EventuallyAsync(() =>
        {
            connection.Input.Move(Random.Shared.NextDouble(), 0, HeldKeys.None);
            return _states.LastOrDefault() == InputState.Elevated;
        });
        Assert.False(connection.Ended.IsCompleted);
    }

    private Task<PcConnection> ConnectAsync() =>
        _agent.ConnectAsync(listen: connection => connection.Input.StateChanged += _states.Enqueue);

    private async Task DoneAsync(string expected)
    {
        for (int turn = 0; turn < 200 && _device.Done != expected; turn++)
        {
            await Task.Delay(25, TestContext.Current.CancellationToken);
        }

        Assert.Equal(expected, _device.Done);
    }
}
