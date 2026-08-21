using SlideControl.Core.Scanning;

namespace SlideControl.Tests;

public class CidrRangeTests
{
    [Theory]
    [InlineData("192.168.1.0/24", true)]
    [InlineData("10.0.0.0/8", true)]
    [InlineData("not-an-ip/24", false)]
    [InlineData("192.168.1.0", false)]
    [InlineData("192.168.1.0/33", false)]
    public void TryParse_ValidatesFormat(string input, bool expectedSuccess)
    {
        var success = CidrRange.TryParse(input, out _, out _);
        Assert.Equal(expectedSuccess, success);
    }

    [Fact]
    public void EnumerateHosts_SlashTwentyFour_ExcludesNetworkAndBroadcast()
    {
        CidrRange.TryParse("192.168.1.0/24", out var network, out var prefix);

        var hosts = CidrRange.EnumerateHosts(network, prefix).Select(ip => ip.ToString()).ToList();

        Assert.Equal(254, hosts.Count);
        Assert.Equal("192.168.1.1", hosts.First());
        Assert.Equal("192.168.1.254", hosts.Last());
        Assert.DoesNotContain("192.168.1.0", hosts);
        Assert.DoesNotContain("192.168.1.255", hosts);
    }

    [Fact]
    public void EnumerateHosts_SlashThirtyOne_IncludesBothAddresses()
    {
        CidrRange.TryParse("192.168.1.0/31", out var network, out var prefix);

        var hosts = CidrRange.EnumerateHosts(network, prefix).Select(ip => ip.ToString()).ToList();

        Assert.Equal(["192.168.1.0", "192.168.1.1"], hosts);
    }

    [Fact]
    public void EnumerateHosts_TooLargeRange_Throws()
    {
        CidrRange.TryParse("10.0.0.0/8", out var network, out var prefix);

        Assert.Throws<ArgumentOutOfRangeException>(() => CidrRange.EnumerateHosts(network, prefix).ToList());
    }
}
