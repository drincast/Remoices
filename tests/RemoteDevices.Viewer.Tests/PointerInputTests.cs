using Avalonia;
using RemoteDevices.Scrcpy.Control;
using RemoteDevices.Viewer.Video;

namespace RemoteDevices.Viewer.Tests;

public sealed class PointerInputTests
{
    private static readonly PixelSize Picture = new(1080, 2400);
    private static readonly Rect Area = new(100, 20, 270, 600);

    [Theory]
    [InlineData(100, 20, 0, 0)]
    [InlineData(235, 320, 540, 1200)]
    [InlineData(369.9, 619.9, 1079, 2399)]
    public void Finds_the_pixel_under_the_mouse(double x, double y, int expectedX, int expectedY) =>
        Assert.Equal(new ScreenPoint(expectedX, expectedY, 1080, 2400), PointerInput.ToScreen(new Point(x, y), Area, Picture, clamp: false));

    [Theory]
    [InlineData(50, 320, 0, 1200)]
    [InlineData(235, 900, 540, 2399)]
    public void Outside_the_picture_only_follows_a_touch_already_started(double x, double y, int expectedX, int expectedY)
    {
        Assert.Null(PointerInput.ToScreen(new Point(x, y), Area, Picture, clamp: false));
        Assert.Equal(new ScreenPoint(expectedX, expectedY, 1080, 2400), PointerInput.ToScreen(new Point(x, y), Area, Picture, clamp: true));
    }

    [Fact]
    public void Does_nothing_before_the_first_picture() =>
        Assert.Null(PointerInput.ToScreen(new Point(10, 10), default, default, clamp: true));
}
