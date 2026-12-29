using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RemoteDevices.Link;
using RemoteDevices.Link.Files;
using RemoteDevices.Link.Messages.Files;
using RemoteDevices.Pc;
using RemoteDevices.Viewer.Services;
using RemoteDevices.Viewer.Text;

namespace RemoteDevices.Viewer.ViewModels;

/// <summary>Lleva archivos al otro PC, uno detrás de otro, y guarda los que vienen de él si la persona dice que sí.</summary>
public sealed partial class PcTransferViewModel(IFilePicker picker, ReceivedFolder folder) : ObservableObject, IFileReception
{
    private readonly Queue<OutgoingFile> _queue = [];
    private readonly List<string> _results = [];
    private PcFiles? _files;
    private string _peer = string.Empty;
    private CancellationTokenSource? _stop;
    private TaskCompletionSource<bool>? _answer;
    private (string Name, long Size) _offered;
    private int _shownPercent;

    /// <summary>Cómo va o cómo fue lo que se envía.</summary>
    [ObservableProperty]
    public partial string? Status { get; private set; }

    [ObservableProperty]
    public partial bool IsBusy { get; private set; }

    /// <summary>Parte guardada allí del archivo actual, de 0 a 100.</summary>
    [ObservableProperty]
    public partial double Percent { get; private set; }

    /// <summary>El otro PC quiere enviar algo.</summary>
    [ObservableProperty]
    public partial string? Question { get; private set; }

    /// <summary>Cómo va o cómo fue lo que llega.</summary>
    [ObservableProperty]
    public partial string? Arrival { get; private set; }

    [ObservableProperty]
    public partial bool IsArriving { get; private set; }

    [ObservableProperty]
    public partial double ArrivalPercent { get; private set; }

    public bool CanSend => _files is not null;

    /// <summary>Empieza con una conexión, antes de recibir nada de ella.</summary>
    public void Open(PcFiles files, string peer)
    {
        ArgumentNullException.ThrowIfNull(files);
        (Status, Arrival) = (null, null);
        (_files, _peer) = (files, peer);
        files.Receive(folder, this);
        TellCanSend();
    }

    public async Task CloseAsync(PcFiles files)
    {
        ArgumentNullException.ThrowIfNull(files);
        if (_files == files)
        {
            _files = null;
            Cancel();
            TellCanSend();
        }

        await files.StopReceivingAsync();
    }

    /// <summary>Al cerrar la app: que no quede nada a medias.</summary>
    public Task StopAsync() => _files?.StopReceivingAsync() ?? Task.CompletedTask;

    /// <summary>Envía lo que se soltó en la ventana o se eligió en el diálogo.</summary>
    public void Send(IReadOnlyCollection<OutgoingFile> chosen, bool hasFolders = false)
    {
        ArgumentNullException.ThrowIfNull(chosen);
        if (_files is not { } files)
        {
            return;
        }

        if (hasFolders)
        {
            _results.Add(UiText.SendOnlyFiles);
        }

        foreach (OutgoingFile file in chosen)
        {
            _queue.Enqueue(file);
        }

        if (!IsBusy)
        {
            _ = WorkAsync(files);
        }
    }

    async Task<bool> IFileReception.AcceptAsync(string name, long size, CancellationToken withdrawn)
    {
        _offered = (name, size);
        var answer = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using CancellationTokenRegistration registration = withdrawn.Register(() => answer.TrySetCanceled(withdrawn));
        Dispatcher.UIThread.Post(() =>
        {
            if (!answer.Task.IsCompleted)
            {
                (_answer, Arrival, Question) = (answer, null, UiText.PcSaveQuestion(_peer, name, size, folder.Path));
            }
        });
        return await answer.Task.ConfigureAwait(false);
    }

    void IFileReception.Advanced(long bytes)
    {
        int percent = _offered.Size == 0 ? 100 : (int)(bytes * 100.0 / _offered.Size);
        if (bytes == 0 || percent > _shownPercent)
        {
            _shownPercent = percent;
            string name = _offered.Name;
            Dispatcher.UIThread.Post(() => (Arrival, IsArriving, ArrivalPercent) = (UiText.PcArriving(name), true, percent));
        }
    }

    void IFileReception.Saved(string name) => EndArrival(UiText.PcArrived(name, folder.Path));

    void IFileReception.Stopped(FileProblem? problem) =>
        EndArrival(problem == FileProblem.Declined ? null : UiText.PcNotArrived(_offered.Name, problem));

    [RelayCommand(CanExecute = nameof(CanSend))]
    private async Task PickAsync()
    {
        IReadOnlyList<OutgoingFile> chosen = await picker.PickAsync();
        if (chosen.Count > 0)
        {
            Send(chosen);
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        _queue.Clear();
        _stop?.Cancel();
    }

    [RelayCommand]
    private void Accept() => Answer(true);

    [RelayCommand]
    private void Decline() => Answer(false);

    private void Answer(bool yes)
    {
        _answer?.TrySetResult(yes);
        (_answer, Question) = (null, null);
    }

    private void EndArrival(string? result) => Dispatcher.UIThread.Post(() =>
        (_answer, Question, IsArriving, Arrival) = (null, null, false, result));

    private void TellCanSend()
    {
        OnPropertyChanged(nameof(CanSend));
        PickCommand.NotifyCanExecuteChanged();
    }

    private async Task WorkAsync(PcFiles files)
    {
        using var stop = new CancellationTokenSource();
        _stop = stop;
        IsBusy = _queue.Count > 0;
        try
        {
            while (_queue.TryDequeue(out OutgoingFile? next))
            {
                (Percent, Status) = (0, UiText.PcSending(next.Name, _queue.Count));
                _results.Add(await SendAsync(files, next, stop.Token));
            }
        }
        finally
        {
            _stop = null;
            IsBusy = false;
            Status = string.Join('\n', _results);
            _results.Clear();
        }
    }

    private async Task<string> SendAsync(PcFiles files, OutgoingFile file, CancellationToken cancellation)
    {
        try
        {
            await using Stream content = await file.OpenAsync();
            var progress = new PercentProgress(content.Length, percent => Percent = percent);
            return UiText.PcSent(file.Name, await files.SendAsync(file.Name, content, content.Length, progress, cancellation));
        }
        catch (OperationCanceledException)
        {
            return UiText.SendCancelled(file.Name);
        }
        catch (FileRefusedException refused)
        {
            return UiText.PcNotSent(file.Name, refused.Problem);
        }
        catch (LinkException)
        {
            _queue.Clear(); // ya no hay a quién
            return UiText.SendFailed(file.Name, "Se cortó la conexión.");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return UiText.SendFailed(file.Name, error.Message);
        }
    }
}
