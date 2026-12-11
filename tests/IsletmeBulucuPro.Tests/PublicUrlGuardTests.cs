using System.Net;
using IsletmeBulucuPro.Services;
using Xunit;

namespace IsletmeBulucuPro.Tests;

public sealed class PublicUrlGuardTests
{
    [Theory]
    [InlineData("::ffff:10.0.0.1")]
    [InlineData("::ffff:127.0.0.1")]
    [InlineData("::ffff:192.168.1.5")]
    [InlineData("10.1.2.3")]
    public void PrivateAddressesAreBlocked(string address) =>
        Assert.False(PublicUrlGuard.IsPublic(IPAddress.Parse(address)));

    [Fact]
    public void PublicAddressIsAllowed() =>
        Assert.True(PublicUrlGuard.IsPublic(IPAddress.Parse("93.184.216.34")));
}
