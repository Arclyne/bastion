using System;
using System.Security.Cryptography;
using Bastion.Domain.Accounts;
using Bastion.Domain.Sessions;
using Xunit;

namespace Bastion.Server.Adapters.Persistence.Tests;

public sealed class TestSessionRepository
{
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

    private void CloseElsewhere(byte[] tokenHash)
    {
        using BastionDbContext otherContext = _database.CreateContext();
        var otherUnitOfWork = new UnitOfWork(otherContext);
        Session sameSession = otherUnitOfWork.Sessions.FindByTokenHash(tokenHash).GetValue();
        sameSession.Close(SessionCloseReason.CredentialsChanged, _now);
        otherUnitOfWork.SaveChanges();
    }
}
