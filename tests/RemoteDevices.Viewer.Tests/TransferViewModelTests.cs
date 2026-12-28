using Avalonia.Headless.XUnit;
using RemoteDevices.Adb;
using RemoteDevices.Android.Devices;
using RemoteDevices.Android.Files;
using RemoteDevices.Viewer.Services;
using RemoteDevices.Viewer.Text;
using RemoteDevices.Viewer.ViewModels;

namespace RemoteDevices.Viewer.Tests;

public sealed class TransferViewModelTests
{
    private readonly StubTransfers _phone = new();
    private readonly TransferViewModel _transfers;

    public TransferViewModelTests()
    {
        _transfers = _phone.ViewModel;
        _transfers.Phone = Device("A1", "Uno");
    }

    [AvaloniaFact]
    public async Task Sends_files_in_order_and_tells_the_final_name()
    {
        _phone.FinalName = "b (1).txt";
        _phone.Chosen = [Outgoing("a.txt"), Outgoing("b.txt")];

        await _transfers.PickCommand.ExecuteAsync(null);
        await FinishAsync();

        Assert.Equal(["send A1 a.txt a.txt", "send A1 b.txt b.txt"], _phone.Calls);
        Assert.Contains(UiText.Sent("b.txt", "b (1).txt"), _transfers.Status, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task Never_installs_without_a_yes()
    {
        _transfers.Send([Outgoing("a.APK")]);
        _transfers.RejectInstallCommand.Execute(null);
        _transfers.ConfirmInstallCommand.Execute(null);
        Assert.Null(_transfers.Question);

        _transfers.Send([Outgoing("b.apk")]);
        _transfers.Phone = Device("B2", "Dos");
        _transfers.ConfirmInstallCommand.Execute(null);
        await FinishAsync();

        Assert.Null(_transfers.Question);
        Assert.Empty(_phone.Calls);
    }

    [AvaloniaFact]
    public async Task Explains_why_an_app_was_not_installed()
    {
        _phone.Error = new AppInstallException("Failure") { Code = "INSTALL_FAILED_VERSION_DOWNGRADE" };
        _transfers.Send([Outgoing("a.apk")]);
        _transfers.ConfirmInstallCommand.Execute(null);
        await FinishAsync();

        Assert.Equal("No se instaló a.apk. El móvil ya tiene una versión más nueva.", _transfers.Status);
    }

    [AvaloniaFact]
    public async Task A_failure_does_not_stop_the_next_file()
    {
        _phone.Error = new AdbException("sin espacio");
        _transfers.Send([Outgoing("a.txt"), Outgoing("b.txt")]);
        await FinishAsync();

        Assert.Equal(2, _phone.Calls.Count);
        Assert.Equal("No se pudo enviar a.txt. sin espacio\nNo se pudo enviar b.txt. sin espacio", _transfers.Status);
    }

    [AvaloniaFact]
    public async Task Cancelling_drops_what_was_waiting()
    {
        _phone.Wait = new TaskCompletionSource().Task;
        _transfers.Send([Outgoing("a.txt"), Outgoing("b.txt")]);
        await Eventually.TrueAsync(() => _transfers.Percent > 0);

        _transfers.CancelCommand.Execute(null);
        await FinishAsync();

        Assert.Single(_phone.Calls);
        Assert.Equal(UiText.SendCancelled("a.txt"), _transfers.Status);
    }

    [AvaloniaFact]
    public async Task Says_that_folders_are_not_sent()
    {
        _transfers.Send([], hasFolders: true);
        Assert.Equal(UiText.SendOnlyFiles, _transfers.Status);

        _transfers.Send([Outgoing("a.txt")], hasFolders: true);
        await FinishAsync();
        Assert.Contains(UiText.SendOnlyFiles, _transfers.Status, StringComparison.Ordinal);
    }

    private static DeviceViewModel Device(string serial, string model) =>
        new(new AndroidDevice(serial, AdbDeviceState.Online) { Model = model });

    /// <summary>Un archivo cuyo contenido es su propio nombre.</summary>
    private static OutgoingFile Outgoing(string name) =>
        new(name, () => Task.FromResult<Stream>(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(name))));

    private Task FinishAsync() => Eventually.TrueAsync(() => !_transfers.IsBusy);
}
