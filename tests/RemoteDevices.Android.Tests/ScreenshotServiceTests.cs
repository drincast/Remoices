using RemoteDevices.Adb;
using RemoteDevices.Android.Screen;
using RemoteDevices.Simulation;

namespace RemoteDevices.Android.Tests;

public sealed class ScreenshotServiceTests : IAsyncDisposable
{
    private readonly FakeAdbServer _server = new();
    private readonly FakePhone _phone = new("A1");
    private readonly ScreenshotService _service;

    public ScreenshotServiceTests()
    {
        _server.Plug(_phone);
        _service = new ScreenshotService(new AdbClient(new AdbEndpoint("127.0.0.1", _server.Port)));
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public ValueTask DisposeAsync() => _server.DisposeAsync();

    [Fact]
    public async Task Returns_the_image_unchanged() =>
        Assert.Equal(_phone.Screenshot, await _service.CaptureAsync("A1", Cancellation));

    [Fact]
    public async Task Rejects_an_incomplete_image()
    {
        _phone.Screenshot = _phone.Screenshot[..^30];

        await Assert.ThrowsAsync<AdbException>(() => _service.CaptureAsync("A1", Cancellation));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Error: no se puede capturar la pantalla ahora mismo")]
    public async Task Rejects_something_that_is_not_an_image(string output)
    {
        _phone.Screenshot = System.Text.Encoding.UTF8.GetBytes(output);

        await Assert.ThrowsAsync<AdbException>(() => _service.CaptureAsync("A1", Cancellation));
    }

    [Fact]
    public async Task Fails_when_the_phone_is_gone()
    {
        _server.Unplug(_phone);

        await Assert.ThrowsAsync<AdbException>(() => _service.CaptureAsync("A1", Cancellation));
    }
}
