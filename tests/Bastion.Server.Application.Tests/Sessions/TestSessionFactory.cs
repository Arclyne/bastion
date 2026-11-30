using System;
using Bastion.Domain.Auditing;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Security;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Application.Tests.Fakes;
using Xunit;

namespace Bastion.Server.Application.Tests.Sessions;

public sealed class TestSessionFactory
{
    private const int AccountId = 42;
    private const string Nickname = "marta_muros";

    private static readonly DateTime _now = new DateTime(2026, 11, 30, 18, 0, 0, DateTimeKind.Utc);
    private static readonly ClientConnection _connection = new ClientConnection("10.0.0.7", "device-1", "0.1.0");
    private static readonly AccessAttempt _attempt = new AccessAttempt(Nickname, _connection, _now);

    private readonly GeneratedToken _token = new FakeSessionTokenGenerator().Generate();

    [Fact]
    public void Create_Token_KeepsOnlyItsHash()
    {
        Session session = SessionFactory.Create(AccountId, _token, _attempt);

        Assert.Equal(_token.TokenHash, session.TokenHash);
    }

    [Fact]
    public void Create_Attempt_StartsTheSessionAtTheAttemptTime()
    {
        Session session = SessionFactory.Create(AccountId, _token, _attempt);

        Assert.Equal(_now, session.StartedAt);
    }

    [Fact]
    public void Create_Attempt_RecordsTheAddressOfTheConnection()
    {
        Session session = SessionFactory.Create(AccountId, _token, _attempt);

        Assert.Equal(_connection.IpAddress, session.IpAddress);
    }

    [Fact]
    public void Create_AccountId_BelongsToTheAccount()
    {
        Session session = SessionFactory.Create(AccountId, _token, _attempt);

        Assert.Equal(AccountId, session.AccountId);
    }
}
