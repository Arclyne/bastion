using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Accounts;
using Bastion.Domain.Auditing;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Rooms;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Application.Tests.Accounts;
using Bastion.Server.Application.Tests.Fakes;
using NSubstitute;
using NSubstitute.Core;
using Xunit;

namespace Bastion.Server.Application.Tests.Sessions;

public sealed class TestLogoutService
{
    private const string Nickname = "marta_muros";
    private const string Email = "marta@example.com";
    private const string UnknownSessionToken = "nobody-session";
    private const int SessionAgeHours = 1;
    private const int SessionId = 41;
    private const int OneSave = 1;

    private static readonly int[] _closedSessionOnly = [SessionId];
    private static readonly DateTime _now = new(2026, 11, 29, 18, 0, 0, DateTimeKind.Utc);
    private static readonly ClientConnection _connection = new("10.0.0.7", "device-1", "0.1.0");

    private static readonly SessionAttempt _attempt = new(
        FakeSessionTokenGenerator.Token,
        _connection,
        _now);

    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeSessionTokenGenerator _tokenGenerator = new();
    private readonly ISessionChannelCloser _sessionChannelCloser = Substitute.For<ISessionChannelCloser>();
    private readonly IPlayingDevice _playingDevice = Substitute.For<IPlayingDevice>();
    private readonly IRoomKeeper _roomKeeper = Substitute.For<IRoomKeeper>();
    private readonly LogoutService _logoutService;
    private int _saveCountWhenClosing;

    public TestLogoutService()
    {
        _logoutService = new LogoutService(
            _unitOfWork,
            _tokenGenerator,
            _sessionChannelCloser,
            _playingDevice,
            _roomKeeper);
    }

    [Fact]
    public void LogOut_OpenSession_ClosesItAsVoluntaryLogout()
    {
        Session session = AddSession();

        _logoutService.LogOut(_attempt);

        Assert.Equal(SessionCloseReason.VoluntaryLogout, session.CloseReason);
    }

    [Fact]
    public void LogOut_NoDevicePlaying_LeavesTheRoom()
    {
        Session session = AddSession();

        _logoutService.LogOut(_attempt);

        _roomKeeper.Received(1).LeaveAfterLogout(session.AccountId, _now);
    }

    [Fact]
    public void LogOut_StillPlayingOnADevice_KeepsTheRoom()
    {
        Session session = AddSession();
        _playingDevice.HasPlayingDevice(session.AccountId).Returns(true);

        _logoutService.LogOut(_attempt);

        _roomKeeper.DidNotReceiveWithAnyArgs().LeaveAfterLogout(default, default);
    }

    [Fact]
    public void LogOut_OpenSession_LooksForThePlayingDeviceOnceItsChannelIsClosing()
    {
        AddSession();

        _logoutService.LogOut(_attempt);

        Received.InOrder(ExpectClosingBeforeLookup);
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
    public void LogOut_OpenSession_ClosesOnlyItsChannel()
    {
        Session session = AddSession();
        FakeSessions.AssignSessionId(session, SessionId);

        _logoutService.LogOut(_attempt);

        _sessionChannelCloser.Received(1).CloseSessionChannels(
            Arg.Is<IReadOnlyCollection<int>>(sessionIds => sessionIds.SequenceEqual(_closedSessionOnly)));
    }

    [Fact]
    public void LogOut_OpenSession_ClosesItsChannelOnceTheLogoutIsSaved()
    {
        AddSession();
        _sessionChannelCloser
            .When(channelCloser => channelCloser.CloseSessionChannels(Arg.Any<IReadOnlyCollection<int>>()))
            .Do(RecordSaveCount);

        _logoutService.LogOut(_attempt);

        Assert.Equal(OneSave, _saveCountWhenClosing);
    }

    [Fact]
    public void LogOut_UnknownSession_ClosesNoChannel()
    {
        AddSession();
        var unknownAttempt = new SessionAttempt(UnknownSessionToken, _connection, _now);
        Action logOut = () => _logoutService.LogOut(unknownAttempt);

        _ = Record.Exception(logOut);

        _sessionChannelCloser.DidNotReceiveWithAnyArgs().CloseSessionChannels(default!);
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

    private void ExpectClosingBeforeLookup()
    {
        _sessionChannelCloser.CloseSessionChannels(Arg.Any<IReadOnlyCollection<int>>());
        _playingDevice.HasPlayingDevice(Arg.Any<int>());
    }

    private void RecordSaveCount(CallInfo call)
    {
        _saveCountWhenClosing = _unitOfWork.SaveCount;
    }

    private Session AddSession()
    {
        Account account = AccountSampleFactory.CreatePending(Nickname, Email);
        _unitOfWork.AccountRepository.AddAccount(account);
        byte[] tokenHash = _tokenGenerator.Hash(FakeSessionTokenGenerator.Token);
        var session = new Session(account.AccountId, tokenHash, _now.AddHours(-SessionAgeHours), _connection);
        _unitOfWork.SessionRepository.Add(session);
        return session;
    }
}
