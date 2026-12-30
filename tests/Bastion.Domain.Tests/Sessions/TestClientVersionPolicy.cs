using System;
using Bastion.Domain.Sessions;
using Xunit;

namespace Bastion.Domain.Tests.Sessions;

public sealed class TestClientVersionPolicy
{
    [Theory]
    [InlineData("0.2.0")]
    [InlineData("0.2.1")]
    [InlineData("0.10.0")]
    [InlineData("1.0.0")]
    public void IsSupported_MinimumOrLater_ReturnsTrue(string clientVersion)
    {
        bool isSupported = ClientVersionPolicy.IsSupported(clientVersion);

        Assert.True(isSupported);
    }

    [Theory]
    [InlineData("0.1.0")]
    [InlineData("0.1.99")]
    [InlineData("0.0.0")]
    [InlineData("")]
    [InlineData("not-a-version")]
    public void IsSupported_OlderOrUnreadable_ReturnsFalse(string clientVersion)
    {
        bool isSupported = ClientVersionPolicy.IsSupported(clientVersion);

        Assert.False(isSupported);
    }

    [Fact]
    public void IsSupported_Null_ThrowsArgumentNullException()
    {
        Action checkVersion = () => ClientVersionPolicy.IsSupported(null!);

        Assert.Throws<ArgumentNullException>("clientVersion", checkVersion);
    }
}
