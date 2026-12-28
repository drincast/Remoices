using RemoteDevices.Adb;
using RemoteDevices.Viewer.ViewModels;

namespace RemoteDevices.Viewer.Tests;

public sealed class AdbSetupViewModelTests
{
    private int _installed;

    [Fact]
    public async Task Downloads_only_when_asked_and_then_retries()
    {
        var installer = new StubInstaller();
        var setup = new AdbSetupViewModel(installer, null, () => _installed++);
        Assert.Equal(0, installer.Calls);

        await setup.InstallCommand.ExecuteAsync(null);

        Assert.Equal(1, installer.Calls);
        Assert.Equal(1, _installed);
        Assert.Null(setup.Status);
    }

    [Fact]
    public async Task Shows_why_the_download_failed()
    {
        var setup = new AdbSetupViewModel(
            new StubInstaller { Error = new AdbException("motivo") }, null, () => _installed++);

        await setup.InstallCommand.ExecuteAsync(null);

        Assert.Contains("motivo", setup.Status, StringComparison.Ordinal);
        Assert.Equal(0, _installed);
    }

    [Fact]
    public void Disables_the_button_when_there_is_no_download() =>
        Assert.False(new AdbSetupViewModel(new StubInstaller { IsSupported = false }, null, () => { }).InstallCommand.CanExecute(null));
}
