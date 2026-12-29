using RemoteDevices.Pc;

namespace RemoteDevices.Agent.Tests;

public sealed class PcAddressTests
{
    [Theory]
    [InlineData("192.168.1.20", "192.168.1.20", 47821, "192.168.1.20")]
    [InlineData(" sala.local:5000 ", "sala.local", 5000, "sala.local:5000")]
    [InlineData("fe80::1", "fe80::1", 47821, "fe80::1")]
    [InlineData("[fe80::1]:5000", "fe80::1", 5000, "[fe80::1]:5000")]
    public void Reads_what_people_type(string typed, string host, int port, string shown)
    {
        Assert.True(PcAddress.TryParse(typed, out PcAddress address));
        Assert.Equal(new PcAddress(host, port), address);
        Assert.Equal(shown, address.ToString());
        Assert.True(PcAddress.TryParse(address.ToString(), out PcAddress again));
        Assert.Equal(address, again);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("192.168.1.20:0")]
    [InlineData("192.168.1.20:70000")]
    [InlineData("dos palabras")]
    [InlineData("http://sala")]
    public void Rejects_what_is_not_an_address(string? typed) => Assert.False(PcAddress.TryParse(typed, out _));
}
