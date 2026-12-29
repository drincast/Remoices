using RemoteDevices.Agent.Linux.Input;

#pragma warning disable CA1416 // son cuentas: no llaman a nada de Linux

namespace RemoteDevices.Agent.Tests.Wayland;

public sealed class ScaledPointerTests
{
    private readonly ScaledPointer _pointer = new(1000, 600, 2);

    /// <summary>Lo que haría GNOME: divide el lugar, no deja salirse, y avanza sin tocar nada.</summary>
    private PointerPoint _desktop = new(-50, -50);

    [Fact]
    public void Reaches_any_place_from_anywhere()
    {
        TimeSpan now = TimeSpan.FromSeconds(100);
        foreach (PointerPoint target in new PointerPoint[] { new(900, 500), new(10, 10), new(499, 299), new(500, 10), new(999, 599), new(0, 599), new(700, 20) })
        {
            now += TimeSpan.FromMilliseconds(10);
            Follow(_pointer.To(target, null, now));
            Assert.Equal(target.X, _desktop.X, 6);
            Assert.Equal(target.Y, _desktop.Y, 6);
        }
    }

    [Fact]
    public void Does_not_pass_through_other_places_while_dragging()
    {
        Follow(_pointer.To(new PointerPoint(700, 400), null, TimeSpan.FromSeconds(1)));

        PointerMove move = _pointer.To(new PointerPoint(710, 390), null, TimeSpan.FromSeconds(1.1));

        Assert.Equal(new PointerMove(null, new PointerPoint(10, -10)), move);
    }

    [Fact]
    public void Starts_from_where_it_was_seen_if_someone_else_moved_it()
    {
        _pointer.To(new PointerPoint(700, 400), null, TimeSpan.FromSeconds(1));

        // Recién movido, lo que se ve todavía es de antes.
        Assert.Equal(new PointerPoint(20, 0), _pointer.To(new PointerPoint(720, 400), new PointerPoint(5, 5), TimeSpan.FromSeconds(1.1)).Advance);
        Assert.Equal(new PointerPoint(620, 300), _pointer.To(new PointerPoint(820, 400), new PointerPoint(200, 100), TimeSpan.FromSeconds(3)).Advance);
    }

    private void Follow(PointerMove move)
    {
        if (move.Place is { } place)
        {
            Assert.InRange(place.X, 0, 999.999);
            Assert.InRange(place.Y, 0, 599.999);
            _desktop = new PointerPoint(place.X / 2, place.Y / 2);
        }

        if (move.Advance is { } advance)
        {
            _desktop = new PointerPoint(_desktop.X + advance.X, _desktop.Y + advance.Y);
        }
    }
}
