using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using Microsoft.Extensions.Logging.Abstractions;
using RemoteDevices.Agent.Core;
using RemoteDevices.Agent.Core.Clipboard;
using RemoteDevices.Agent.Core.Files;
using RemoteDevices.Agent.Core.Input;
using RemoteDevices.Agent.Core.Screen;
using RemoteDevices.Agent.Tests;
using RemoteDevices.Link.Files;
using RemoteDevices.Link.Messages.Clipboard;
using RemoteDevices.Link.Messages.Files;
using RemoteDevices.Viewer.Services;
using RemoteDevices.Viewer.Text;
using RemoteDevices.Viewer.ViewModels;
using RemoteDevices.Viewer.Views;

namespace RemoteDevices.Viewer.Tests;

/// <summary>El portapapeles y los archivos, desde la ventana del visor hasta un agente de verdad y de vuelta.</summary>
public sealed class PcSharingTests : IDisposable
{
    private readonly TempFolder _there = new();
    private readonly TempFolder _here = new();
    private readonly StubClipboardDevice _device = new();
    private readonly PcSharing _sharing;
    private readonly AgentFixture _agent;
    private AgentFiles? _files;

    public PcSharingTests()
    {
        _sharing = new PcSharing { Folder = _here.Path };
        _agent = new AgentFixture(
            session => new ScreenFeature(session, new StubScreens(), NullLogger.Instance),
            session => new InputFeature(session, new StubInput(), NullLogger.Instance),
            session => new ClipboardFeature(session, _device, NullLogger.Instance),
            session => _files!.Open(session));
        _files = new AgentFiles(new ReceivedFolder(_there.Path), _agent.Peers, _agent.History, NullLogger.Instance);
    }

    private static CancellationToken Limit => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _agent.Dispose();
        _there.Dispose();
        _here.Dispose();
    }

    [AvaloniaFact]
    public async Task What_was_copied_here_goes_there_on_connecting_and_on_coming_back()
    {
        _sharing.Clipboard.Text = "uno\r\ndos";
        (Window window, PcScreenViewModel view) = await OpenAsync();
        await Eventually.TrueAsync(() => _device.Text == "uno\ndos");

        await view.Clipboard.OfferAsync(); // lo mismo otra vez
        _sharing.Clipboard.Text = "tres";
        await view.Clipboard.OfferAsync();

        await Eventually.TrueAsync(() => _device.Text == "tres");
        Assert.Equal(2, _device.Writes);
        Assert.Equal(0, _sharing.Clipboard.Writes);
        await CloseAsync(window, view);
    }

    [AvaloniaFact]
    public async Task What_is_copied_there_is_left_here_and_does_not_go_back()
    {
        (Window window, PcScreenViewModel view) = await OpenAsync();

        _device.Copy("de allá\ncon ñ");
        await Eventually.TrueAsync(() => _sharing.Clipboard.Text == $"de allá{Environment.NewLine}con ñ");
        await view.Clipboard.OfferAsync();
        _device.Copy("fin");
        await Eventually.TrueAsync(() => _sharing.Clipboard.Text == "fin");

        Assert.Equal(0, _device.Writes);
        await CloseAsync(window, view);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Nothing_is_shared_when_it_is_off_or_only_watching(bool watching)
    {
        _sharing.Clipboard.Text = "secreto";
        _sharing.Preferences.ShareClipboard = watching;
        (Window window, PcScreenViewModel view) = await OpenAsync(picture => picture.IsControlling = !watching);
        await view.Clipboard.OfferAsync();
        Assert.False(_device.IsWatched);
        Assert.Equal(0, _device.Writes);

        _sharing.Preferences.ShareClipboard = true;
        view.Picture.IsControlling = true;
        await Eventually.TrueAsync(() => _device.Text == "secreto");

        view.Picture.IsControlling = false;
        await Eventually.TrueAsync(() => !_device.IsWatched);
        await CloseAsync(window, view);
    }

    [AvaloniaFact]
    public async Task Explains_what_did_not_pass()
    {
        (Window window, PcScreenViewModel view) = await OpenAsync();
        string long_ = new('x', ClipboardText.MaximumBytes + 1);

        _sharing.Clipboard.Text = long_;
        await view.Clipboard.OfferAsync();
        Assert.Equal(UiText.PcClipboardTooLong, view.Clipboard.Notice);

        _device.Copy(long_);
        await Eventually.TrueAsync(() => view.Clipboard.Notice == UiText.PcClipboardState(ClipboardState.TooLong));
        _device.Copy("corto");
        await Eventually.TrueAsync(() => view.Clipboard.Notice is null);
        _device.Change(ClipboardState.Unavailable);
        await Eventually.TrueAsync(() => view.Clipboard.Notice == UiText.PcClipboardState(ClipboardState.Unavailable));

        await CloseAsync(window, view);
        Assert.Null(view.Clipboard.Notice);
    }

    [AvaloniaFact]
    public async Task Sends_the_chosen_files_in_order()
    {
        await File.WriteAllTextAsync(_there.File("b.txt"), "ya estaba", Limit);
        (Window window, PcScreenViewModel view) = await OpenAsync();
        _sharing.Chosen = [Outgoing("a.txt"), Outgoing("b.txt"), new("c.txt", () => throw new IOException("ocupado"))];

        await view.Transfers.PickCommand.ExecuteAsync(null);
        await Eventually.TrueAsync(() => !view.Transfers.IsBusy);

        Assert.Equal(
            string.Join('\n', UiText.PcSent("a.txt", "a.txt"), UiText.PcSent("b.txt", "b (1).txt"), UiText.SendFailed("c.txt", "ocupado")),
            view.Transfers.Status);
        Assert.Equal("a.txt", await File.ReadAllTextAsync(_there.File("a.txt"), Limit));
        await CloseAsync(window, view);
        Assert.False(view.Transfers.PickCommand.CanExecute(null));
    }

    [AvaloniaFact]
    public async Task Cancelling_or_losing_the_connection_drops_the_rest()
    {
        (Window window, PcScreenViewModel view) = await OpenAsync();
        view.Transfers.Send([Endless("a.bin"), Outgoing("b.txt")]);
        await Eventually.TrueAsync(() => view.Transfers.Percent >= 20);

        view.Transfers.CancelCommand.Execute(null);
        await Eventually.TrueAsync(() => !view.Transfers.IsBusy);
        Assert.Equal(UiText.SendCancelled("a.bin"), view.Transfers.Status);
        await Eventually.TrueAsync(() => Directory.GetFiles(_there.Path).Length == 0);

        view.Transfers.Send([Endless("c.bin"), Outgoing("d.txt")]);
        await Eventually.TrueAsync(() => view.Transfers.Percent >= 20);
        _agent.Host.Cut();
        await Eventually.TrueAsync(() => !view.IsOn && !view.Transfers.IsBusy);

        Assert.StartsWith("No se pudo enviar c.bin", view.Transfers.Status, StringComparison.Ordinal);
        Assert.DoesNotContain("d.txt", view.Transfers.Status, StringComparison.Ordinal);
        window.Close();
    }

    [AvaloniaFact]
    public async Task Asks_before_saving_what_the_other_pc_sends()
    {
        (Window window, PcScreenViewModel view) = await OpenAsync();
        await File.WriteAllTextAsync(_there.File("foto.jpg"), "contenido", Limit);

        _files!.Send(_there.File("foto.jpg"));
        await Eventually.TrueAsync(() => view.Transfers.Question is not null);
        Assert.Equal(UiText.PcSaveQuestion("Agente", "foto.jpg", 9, _here.Path), view.Transfers.Question);
        Assert.Empty(Directory.GetFiles(_here.Path));
        view.Transfers.DeclineCommand.Execute(null);
        await Eventually.TrueAsync(() => _files.Status == AgentText.NotSent("foto.jpg", "Visor", FileProblem.Declined));
        Assert.Null(view.Transfers.Arrival);

        _files.Send(_there.File("foto.jpg"));
        await Eventually.TrueAsync(() => view.Transfers.Question is not null);
        view.Transfers.AcceptCommand.Execute(null);
        await Eventually.TrueAsync(() => view.Transfers.Arrival == UiText.PcArrived("foto.jpg", _here.Path));
        Assert.Equal("contenido", await File.ReadAllTextAsync(_here.File("foto.jpg"), Limit));
        Assert.False(view.Transfers.IsArriving);
        Assert.Null(view.Transfers.Question);
        await CloseAsync(window, view);
    }

    [AvaloniaFact]
    public async Task The_question_goes_away_with_the_connection()
    {
        (Window window, PcScreenViewModel view) = await OpenAsync();
        await File.WriteAllTextAsync(_there.File("a.txt"), "a", Limit);
        _files!.Send(_there.File("a.txt"));
        await Eventually.TrueAsync(() => view.Transfers.Question is not null);

        _agent.Host.Cut();

        await Eventually.TrueAsync(() => view.Transfers.Question is null && !view.IsOn);
        view.Transfers.AcceptCommand.Execute(null);
        Assert.Empty(Directory.GetFiles(_here.Path));
        window.Close();
    }

    [AvaloniaFact]
    public async Task Files_dropped_on_the_window_are_sent()
    {
        (Window window, PcScreenViewModel view) = await OpenAsync();
        await File.WriteAllTextAsync(_here.File("suelto.txt"), "hola", Limit);
        IStorageFile file = (await window.StorageProvider.TryGetFileFromPathAsync(new Uri(_here.File("suelto.txt"))))!;
        var dragged = new DataTransfer();
        dragged.Add(DataTransferItem.CreateFile(file));
        Border hint = window.GetVisualDescendants().OfType<Border>().Single(border => border.Name == "PcDropHint");

        window.DragDrop(new Point(300, 300), RawDragEventType.DragOver, dragged, DragDropEffects.Copy);
        Assert.True(hint.IsVisible);
        window.DragDrop(new Point(300, 300), RawDragEventType.Drop, dragged, DragDropEffects.Copy);

        Assert.False(hint.IsVisible);
        await Eventually.TrueAsync(() => File.Exists(_there.File("suelto.txt")));
        await CloseAsync(window, view);
    }

    [Theory]
    [InlineData(999, "999 bytes")]
    [InlineData(1500, "2 kB")]
    [InlineData(3_200_000, "3,2 MB")]
    [InlineData(5_000_000_000, "5,0 GB")]
    public void Tells_sizes_as_people_do(long bytes, string expected) =>
        Assert.Equal(expected, UiText.Size(bytes).Replace('.', ','));

    private static OutgoingFile Outgoing(string name) =>
        new(name, () => Task.FromResult<Stream>(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(name))));

    /// <summary>Da la mitad y se queda esperando.</summary>
    private static OutgoingFile Endless(string name) => new(name, () => Task.FromResult<Stream>(new HalfStream()));

    private static async Task CloseAsync(Window window, PcScreenViewModel view)
    {
        view.ToggleCommand.Execute(null);
        await Eventually.TrueAsync(() => !view.IsOn && !view.Transfers.CanSend);
        window.Close();
    }

    private async Task<(Window Window, PcScreenViewModel View)> OpenAsync(Action<PcPictureViewModel>? prepare = null)
    {
        PcScreenViewModel view = _sharing.For(_agent.Viewer, new PcViewModel(await _agent.PairAsync()));
        prepare?.Invoke(view.Picture);
        var window = new Window { Width = 900, Height = 700, Content = new PcScreenView { DataContext = view } };
        window.Show();
        view.ToggleCommand.Execute(null);
        await Eventually.TrueAsync(() => view.Picture.HasPicture);
        return (window, view);
    }

    private sealed class HalfStream() : MemoryStream(new byte[2_000_000])
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (Position >= 1_200_000)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            return await base.ReadAsync(buffer, cancellationToken);
        }
    }
}
