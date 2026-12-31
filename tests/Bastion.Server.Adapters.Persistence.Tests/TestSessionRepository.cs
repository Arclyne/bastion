using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using Bastion.Domain.Accounts;
using Bastion.Domain.Auditing;
using Bastion.Domain.Sessions;
using Xunit;

namespace Bastion.Server.Adapters.Persistence.Tests;

public sealed class TestSessionRepository
{
    private const string Nickname = "marta_muros";
    private const long NotStoredId = 0;

    private static readonly DateTime _now = new(2026, 12, 29, 18, 0, 0, DateTimeKind.Utc);
    private static readonly ClientConnection _connection = new("10.0.0.7", "device-1", "0.1.0");

    private readonly BastionDatabase _database;

    public TestSessionRepository(BastionDatabase database)
    {
        _database = database;
    }

    [Fact]
    public void IsOpen_OpenSession_ReturnsTrue()
    {
        using BastionDbContext context = _database.CreateContext();
        var unitOfWork = new UnitOfWork(context);
        Session session = AddSession(unitOfWork);

        bool isOpen = unitOfWork.Sessions.IsOpen(session.SessionId);

        Assert.True(isOpen);
    }

    [Fact]
    public void IsOpen_ClosedByAnotherRequest_ReturnsFalse()
    {
        using BastionDbContext context = _database.CreateContext();
        var unitOfWork = new UnitOfWork(context);
        Session session = AddSession(unitOfWork);
        CloseElsewhere(session.TokenHash);

        bool isOpen = unitOfWork.Sessions.IsOpen(session.SessionId);

        Assert.False(isOpen);
    }

    [Fact]
    public void ListExpired_AtItsExpiry_ReturnsTheSession()
    {
        using BastionDbContext context = _database.CreateContext();
        var unitOfWork = new UnitOfWork(context);
        Session session = AddSession(unitOfWork);

        IReadOnlyList<Session> expiredSessions = unitOfWork.Sessions.ListExpired(session.ExpiresAt);

        Assert.Contains(session, expiredSessions);
    }

    [Fact]
    public void ListExpired_BeforeItsExpiry_LeavesTheSessionOut()
    {
        using BastionDbContext context = _database.CreateContext();
        var unitOfWork = new UnitOfWork(context);
        Session session = AddSession(unitOfWork);

        IReadOnlyList<Session> expiredSessions = unitOfWork.Sessions.ListExpired(_now);

        Assert.DoesNotContain(session, expiredSessions);
    }

    [Fact]
    public void ListExpired_SessionAlreadyClosed_LeavesItOut()
    {
        using BastionDbContext context = _database.CreateContext();
        var unitOfWork = new UnitOfWork(context);
        Session session = AddSession(unitOfWork);
        CloseElsewhere(session.TokenHash);

        IReadOnlyList<Session> expiredSessions = unitOfWork.Sessions.ListExpired(session.ExpiresAt);

        Assert.DoesNotContain(session, expiredSessions);
    }

    [Fact]
    public void SaveChanges_ExpiredSession_StoresTheExpiredReason()
    {
        using BastionDbContext context = _database.CreateContext();
        var unitOfWork = new UnitOfWork(context);
        Session session = AddSession(unitOfWork);
        session.Expire(session.ExpiresAt);

        unitOfWork.SaveChanges();

        Session storedSession = ReadElsewhere(session.TokenHash);
        Assert.Equal(SessionCloseReason.Expired, storedSession.CloseReason);
    }

    [Fact]
    public void SaveChanges_SessionExpiredRecord_IsStored()
    {
        using BastionDbContext context = _database.CreateContext();
        var unitOfWork = new UnitOfWork(context);
        Session session = AddSession(unitOfWork);
        var attempt = new AccessAttempt(Nickname, _connection, session.ExpiresAt);
        var accessLog = new AccessLog(AccessLogResult.SessionExpired, attempt, session.AccountId);
        unitOfWork.AccessLogs.Add(accessLog);

        unitOfWork.SaveChanges();

        Assert.NotEqual(NotStoredId, accessLog.AccessLogId);
    }

    [Fact]
    public void SaveChanges_ClientOutdatedRecord_IsStored()
    {
        using BastionDbContext context = _database.CreateContext();
        var unitOfWork = new UnitOfWork(context);
        var attempt = new AccessAttempt(Nickname, _connection, _now);
        var accessLog = new AccessLog(AccessLogResult.ClientOutdated, attempt, accountId: null);
        unitOfWork.AccessLogs.Add(accessLog);

        unitOfWork.SaveChanges();

        Assert.NotEqual(NotStoredId, accessLog.AccessLogId);
    }

    [Fact]
    public void SaveChanges_PasswordChangeRejectedRecord_IsStored()
    {
        using BastionDbContext context = _database.CreateContext();
        var unitOfWork = new UnitOfWork(context);
        Session session = AddSession(unitOfWork);
        var attempt = new AccessAttempt(Nickname, _connection, _now);
        var accessLog = new AccessLog(AccessLogResult.PasswordChangeRejected, attempt, session.AccountId);
        unitOfWork.AccessLogs.Add(accessLog);

        unitOfWork.SaveChanges();

        Assert.NotEqual(NotStoredId, accessLog.AccessLogId);
    }

    private Session AddSession(UnitOfWork unitOfWork)
    {
        NewPlayerAccount registration = AccountSampleFactory.CreateRegistration();
        int accountId = _database.SaveAccount(AccountSampleFactory.Create(registration));
        byte[] token = Guid.NewGuid().ToByteArray();
        byte[] tokenHash = SHA256.HashData(token);
        var session = new Session(accountId, tokenHash, _now, _connection);
        unitOfWork.Sessions.Add(session);
        unitOfWork.SaveChanges();
        return session;
    }

    private Session ReadElsewhere(byte[] tokenHash)
    {
        using BastionDbContext otherContext = _database.CreateContext();
        var otherUnitOfWork = new UnitOfWork(otherContext);
        return otherUnitOfWork.Sessions.FindByTokenHash(tokenHash).GetValue();
    }

    private void CloseElsewhere(byte[] tokenHash)
    {
        using BastionDbContext otherContext = _database.CreateContext();
        var otherUnitOfWork = new UnitOfWork(otherContext);
        Session sameSession = otherUnitOfWork.Sessions.FindByTokenHash(tokenHash).GetValue();
        sameSession.Close(SessionCloseReason.CredentialsChanged, _now);
        otherUnitOfWork.SaveChanges();
    }
}
