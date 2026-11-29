using System;
using Bastion.Domain.Accounts;
using Bastion.Domain.Auditing;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Application.Tests.Accounts;
using Bastion.Server.Application.Tests.Fakes;
using Xunit;

namespace Bastion.Server.Application.Tests.Sessions;

public sealed class TestLogoutService
{
    private const string Nickname = "marta_muros";
    private const string Email = "marta@example.com";
    private const string UnknownSessionToken = "nobody-session";
    private const int SessionAgeHours = 1;

    private static readonly DateTime _now = new DateTime(2026, 11, 29, 18, 0, 0, DateTimeKind.Utc);
    private static readonly ClientConnection _connection = new ClientConnection("10.0.0.7", "device-1", "0.1.0");
    private static readonly SessionAttempt _attempt = new SessionAttempt(
        FakeSessionTokenGenerator.Token,
        _connection,
        _now);

    private readonly FakeUnitOfWork _unitOfWork = new FakeUnitOfWork();
    private readonly FakeSessionTokenGenerator _tokenGenerator = new FakeSessionTokenGenerator();
    private readonly LogoutService _logoutService;

    public TestLogoutService()
    {
        _logoutService = new LogoutService(_unitOfWork, _tokenGenerator);
    }

    [Fact]
    public void LogOut_OpenSession_ClosesItAsVoluntaryLogout()
    {
        Session session = AddSession();

        _logoutService.LogOut(_attempt);

        Assert.Equal(SessionCloseReason.VoluntaryLogout, session.CloseReason);
    }

    [Fact]
    public void LogOut_OpenSession_RecordsVoluntaryLogout()
    {
        AddSession();

        _logoutService.LogOut(_attempt);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[0];
        Assert.Equal(AccessLogResult.VoluntaryLogout, accessLog.Result);
    }

    [Fact]
    public void LogOut_ClosedSession_ThrowsInvalidSessionException()
    {
        Session session = AddSession();
        session.Close(SessionCloseReason.CredentialsChanged, _now);

        Action logOut = () => _logoutService.LogOut(_attempt);

        Assert.Throws<InvalidSessionException>(logOut);
    }

    [Fact]
    public void LogOut_UnknownSession_ThrowsInvalidSessionException()
    {
        AddSession();
        var unknownAttempt = new SessionAttempt(UnknownSessionToken, _connection, _now);

        Action logOut = () => _logoutService.LogOut(unknownAttempt);

        Assert.Throws<InvalidSessionException>(logOut);
    }

    private Session AddSession()
    {
        Account account = AccountSampleFactory.CreatePending(Nickname, Email);
        _unitOfWork.AccountRepository.AddAccount(account);
        byte[] tokenHash = _tokenGenerator.Hash(FakeSessionTokenGenerator.Token);
        var ticket = new SessionTicket(tokenHash, _now.AddHours(-SessionAgeHours));
        var session = new Session(account.AccountId, ticket, _connection);
        _unitOfWork.SessionRepository.Add(session);
        return session;
    }
}
