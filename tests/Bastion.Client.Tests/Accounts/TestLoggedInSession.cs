using System;
using Bastion.Client.Networking.Accounts;
using Xunit;

namespace Bastion.Client.Tests.Accounts;

public sealed class TestLoggedInSession
{
    private const string Token = "session-token";
    private const string Nickname = "marta_muros";
    private const string PreferredLanguage = "es-MX";

    [Theory]
    [InlineData(null, Nickname)]
    [InlineData("", Nickname)]
    [InlineData(Token, null)]
    [InlineData(Token, "")]
    public void Constructor_IncompleteSession_ThrowsArgumentException(string? token, string? nickname)
    {
        Action create = () => _ = new LoggedInSession(token!, nickname!, PreferredLanguage);

        Assert.ThrowsAny<ArgumentException>(create);
    }
}
