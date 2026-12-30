using System;
using Bastion.Client.Screens.Login;
using Bastion.Domain.Sessions;
using Xunit;

namespace Bastion.Client.Tests.Accounts;

public sealed class TestClientVersion
{
    private const int VersionFieldCount = 3;

    [Fact]
    public void IsSupported_VersionOfThisGame_ReturnsTrue()
    {
        Version? version = typeof(LoginViewModel).Assembly.GetName().Version;
        string clientVersion = version?.ToString(VersionFieldCount) ?? string.Empty;

        bool isSupported = ClientVersionPolicy.IsSupported(clientVersion);

        Assert.True(isSupported);
    }
}
