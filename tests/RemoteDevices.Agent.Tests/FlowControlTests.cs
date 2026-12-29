using RemoteDevices.Agent.Core.Screen;

namespace RemoteDevices.Agent.Tests;

public sealed class FlowControlTests : IDisposable
{
    private readonly ManualTime _time = new();
    private readonly FlowControl _flow;

    public FlowControlTests() => _flow = new FlowControl(_time);

    public void Dispose() => _flow.Dispose();

    [Fact]
    public void Lets_only_a_few_pictures_travel_at_once()
    {
        for (long id = 1; id <= 3; id++)
        {
            Assert.True(_flow.Wait(TimeSpan.Zero));
            _flow.Sent(id);
        }

        Assert.False(_flow.Wait(TimeSpan.Zero));
        Assert.True(_flow.Shown(1));
        Assert.True(_flow.Wait(TimeSpan.Zero));
    }

    [Fact]
    public void Only_accepts_the_pictures_in_the_order_they_left()
    {
        _flow.Sent(1);
        _flow.Sent(2);

        Assert.False(_flow.Shown(2));
        Assert.False(_flow.Shown(9));
        Assert.False(_flow.Shown(9));
    }

    [Fact]
    public void Lowers_the_quality_when_late_and_recovers_it_little_by_little()
    {
        Show(times: 2, milliseconds: 300);
        int late = _flow.Qp;
        Assert.True(late > FlowControl.BestQp);

        Show(times: 5, milliseconds: 20);
        Assert.Equal(late - 1, _flow.Qp);

        Show(times: 100, milliseconds: 20);
        Assert.Equal(FlowControl.BestQp, _flow.Qp);
    }

    [Fact]
    public void Never_goes_below_a_readable_quality()
    {
        Show(times: 50, milliseconds: 2000);
        Assert.InRange(_flow.Qp, FlowControl.BestQp + 1, 40);

        _flow.Settle();
        Assert.Equal(FlowControl.BestQp, _flow.Qp);
    }

    private void Show(int times, int milliseconds)
    {
        for (int turn = 0; turn < times; turn++)
        {
            _flow.Sent(turn);
            _time.Advance(TimeSpan.FromMilliseconds(milliseconds));
            Assert.True(_flow.Shown(turn));
        }
    }

    /// <summary>Un reloj que solo avanza cuando la prueba lo dice.</summary>
    private sealed class ManualTime : TimeProvider
    {
        private long _now;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _now;

        public void Advance(TimeSpan time) => _now += time.Ticks;
    }
}
