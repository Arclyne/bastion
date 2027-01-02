using System;
using Bastion.Domain.Sessions;
using Xunit;

namespace Bastion.Domain.Tests.Sessions;

public sealed class TestSession
{
    private const int AccountId = 1;
    private const int HoursAfterIssue = 1;
    private const int HoursAfterExpiry = 72;

    private static readonly DateTime _issuedAt = new(2026, 10, 15, 12, 0, 0, DateTimeKind.Utc);
    private static readonly ClientConnection _connection = new("10.0.0.7", "device-1", "0.1.0");
    private static readonly byte[] _tokenHash = [1, 2, 3];

    [Fact]
    public void IsActiveAt_BeforeExpiry_ReturnsTrue()
    {
        Session session = CreateSession();
        DateTime beforeExpiry = _issuedAt.AddHours(HoursAfterIssue);

        bool isActive = session.IsActiveAt(beforeExpiry);

        Assert.True(isActive);
    }

    [Fact]
    public void IsActiveAt_AtExpiry_ReturnsFalse()
    {
        Session session = CreateSession();
        DateTime expiry = _issuedAt.AddHours(Session.MaximumLifetimeHours);

        bool isActive = session.IsActiveAt(expiry);

        Assert.False(isActive);
    }

    [Fact]
    public void Close_OpenSession_StopsBeingActive()
    {
        Session session = CreateSession();
        DateTime closedAt = _issuedAt.AddHours(HoursAfterIssue);

        session.Close(SessionCloseReason.VoluntaryLogout, closedAt);

        Assert.False(session.IsActiveAt(closedAt));
    }

    [Fact]
    public void Close_OpenSession_KeepsTheReason()
    {
        Session session = CreateSession();
        DateTime closedAt = _issuedAt.AddHours(HoursAfterIssue);

        session.Close(SessionCloseReason.CredentialsChanged, closedAt);

        Assert.Equal(SessionCloseReason.CredentialsChanged, session.CloseReason);
    }

    [Fact]
    public void Close_ClosedSession_ThrowsInvalidOperationException()
    {
        Session session = CreateSession();
        DateTime closedAt = _issuedAt.AddHours(HoursAfterIssue);
        session.Close(SessionCloseReason.VoluntaryLogout, closedAt);

        Action closeAgain = () => session.Close(SessionCloseReason.VoluntaryLogout, closedAt);

        Assert.Throws<InvalidOperationException>(closeAgain);
    }

    [Fact]
    public void Expire_AtExpiry_KeepsTheExpiredReason()
    {
        Session session = CreateSession();

        session.Expire(session.ExpiresAt);

        Assert.Equal(SessionCloseReason.Expired, session.CloseReason);
    }

    [Fact]
    public void Expire_LongAfterExpiry_EndsWhenItExpired()
    {
        Session session = CreateSession();
        DateTime longAfterExpiry = session.ExpiresAt.AddHours(HoursAfterExpiry);

        session.Expire(longAfterExpiry);

        Assert.Equal(session.ExpiresAt, session.EndedAt);
    }

    [Fact]
    public void Expire_BeforeExpiry_ThrowsInvalidOperationException()
    {
        Session session = CreateSession();
        DateTime justBeforeExpiry = session.ExpiresAt.AddTicks(-1);

        Action expire = () => session.Expire(justBeforeExpiry);

        Assert.Throws<InvalidOperationException>(expire);
    }

    [Fact]
    public void Expire_ClosedSession_ThrowsInvalidOperationException()
    {
        Session session = CreateSession();
        session.Close(SessionCloseReason.VoluntaryLogout, _issuedAt.AddHours(HoursAfterIssue));

        Action expire = () => session.Expire(session.ExpiresAt);

        Assert.Throws<InvalidOperationException>(expire);
    }

    private static Session CreateSession()
    {
        return new Session(AccountId, _tokenHash, _issuedAt, _connection);
    }
}
