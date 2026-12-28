using RemoteDevices.Android.Files;
using RemoteDevices.Viewer.Services;
using RemoteDevices.Viewer.ViewModels;

namespace RemoteDevices.Viewer.Tests;

/// <summary>Anota lo que llega al móvil: "send serie nombre contenido" o "install serie contenido".</summary>
internal sealed class StubTransfers : IPhoneFiles, IAppInstaller, IFilePicker
{
    public StubTransfers() => ViewModel = new TransferViewModel(this, this, this);

    public TransferViewModel ViewModel { get; }

    public List<string> Calls { get; } = [];

    public IReadOnlyList<OutgoingFile> Chosen { get; set; } = [];

    /// <summary>Nombre con el que queda el archivo, si no es el suyo.</summary>
    public string? FinalName { get; set; }

    public Exception? Error { get; set; }

    /// <summary>Si existe, cada envío espera hasta que termine.</summary>
    public Task Wait { get; set; } = Task.CompletedTask;

    public Task<IReadOnlyList<OutgoingFile>> PickAsync() => Task.FromResult(Chosen);

    public async Task<string> SendAsync(
        string serial, string name, Stream content, IProgress<long>? progress = null, CancellationToken cancellation = default)
    {
        await AnswerAsync($"send {serial} {name}", content, progress, cancellation);
        return FinalName ?? name;
    }

    public Task InstallAsync(string serial, Stream apk, IProgress<long>? progress = null, CancellationToken cancellation = default) =>
        AnswerAsync($"install {serial}", apk, progress, cancellation);

    private async Task AnswerAsync(string call, Stream content, IProgress<long>? progress, CancellationToken cancellation)
    {
        Calls.Add($"{call} {await new StreamReader(content).ReadToEndAsync(cancellation)}");
        progress?.Report(content.Length / 2);
        await Wait.WaitAsync(cancellation);
        if (Error is not null)
        {
            throw Error;
        }
    }
}
