using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Accounts;
using Bastion.Domain.Auditing;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Application.Tests.Accounts;
using Bastion.Server.Application.Tests.Fakes;
using NSubstitute;
using NSubstitute.Core;
using Xunit;

namespace Bastion.Server.Application.Tests.Sessions;

public sealed class TestSessionExpiryService
{
    private const string Nickname = "marta_muros";
    private const string Email = "marta@example.com";
    private const string OtherNickname = "pedro_peon";
    private const string OtherEmail = "pedro@example.com";
    private const string OtherFriendCode = "PDR7HX";
    private const int AccountId = 4;
    private const int OtherAccountId = 5;
    private const int ExpiredSessionId = 76;
    private const int SecondExpiredSessionId = 77;
    private const int ActiveSessionId = 78;
    private const int ExpiredSessionAgeHours = 30;
    private const int ActiveSessionAgeHours = 1;
    private const int NoSaves = 0;
    private const int OneSave = 1;
    private const int TwoRecords = 2;

    private static readonly DateTime _now = new(2026, 12, 29, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _expiredSessionStart = _now.AddHours(-ExpiredSessionAgeHours);
    private static readonly DateTime _activeSessionStart = _now.AddHours(-ActiveSessionAgeHours);
    private static readonly ClientConnection _connection = new("10.0.0.7", "device-1", "0.1.0");
    private static readonly byte[] _tokenHash = [4, 5, 6];
    private static readonly int[] _expiredSessionOnly = [ExpiredSessionId];
    private static readonly string?[] _bothNicknames = [Nickname, OtherNickname];

    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly ISessionChannelCloser _sessionChannelCloser = Substitute.For<ISessionChannelCloser>();
    private readonly SessionExpiryService _expiryService;
    private int _saveCountWhenClosing;

    public TestSessionExpiryService()
    {
        _expiryService = new SessionExpiryService(_unitOfWork, _sessionChannelCloser);
    }

    [Fact]
    public void CloseExpiredSessions_ExpiredSession_ClosesItAsExpired()
    {
        Session session = AddExpiredSession(AddAccount());

        _expiryService.CloseExpiredSessions(_now);

        Assert.Equal(SessionCloseReason.Expired, session.CloseReason);
    }

    [Fact]
    public void CloseExpiredSessions_ExpiredSession_RecordsSessionExpired()
    {
        AddExpiredSession(AddAccount());

        _expiryService.CloseExpiredSessions(_now);

        AccessLog accessLog = Assert.Single(_unitOfWork.AccessLogRepository.AccessLogs);
        Assert.Equal(AccessLogResult.SessionExpired, accessLog.Result);
    }

    [Fact]
    public void CloseExpiredSessions_ExpiredSession_RecordsItWhenItExpired()
    {
        Session session = AddExpiredSession(AddAccount());

        _expiryService.CloseExpiredSessions(_now);

        AccessLog accessLog = Assert.Single(_unitOfWork.AccessLogRepository.AccessLogs);
        Assert.Equal(session.ExpiresAt, accessLog.OccurredAt);
    }

    [Fact]
    public void CloseExpiredSessions_ExpiredSession_RecordsItsAddress()
    {
        AddExpiredSession(AddAccount());

        _expiryService.CloseExpiredSessions(_now);

        AccessLog accessLog = Assert.Single(_unitOfWork.AccessLogRepository.AccessLogs);
        Assert.Equal(_connection.IpAddress, accessLog.IpAddress);
    }

    [Fact]
    public void CloseExpiredSessions_ExpiredSession_RecordsItsAccount()
    {
        AddExpiredSession(AddAccount());

        _expiryService.CloseExpiredSessions(_now);

        AccessLog accessLog = Assert.Single(_unitOfWork.AccessLogRepository.AccessLogs);
        Assert.Equal(AccountId, accessLog.AccountId);
    }

    [Fact]
    public void CloseExpiredSessions_SessionsOfTwoAccounts_RecordsTheNicknameOfEach()
    {
        AddExpiredSession(AddAccount());
        AddExpiredSession(AddOtherAccount());

        _expiryService.CloseExpiredSessions(_now);

        IEnumerable<string?> recordedNicknames = _unitOfWork.AccessLogRepository.AccessLogs
            .Select(accessLog => accessLog.EnteredIdentifier);
        Assert.Equal(_bothNicknames, recordedNicknames);
    }

    [Fact]
    public void CloseExpiredSessions_TwoSessionsOfOneAccount_ClosesBoth()
    {
        Account account = AddAccount();
        AddExpiredSession(account);
        AddExpiredSession(account);

        _expiryService.CloseExpiredSessions(_now);

        Assert.All(_unitOfWork.SessionRepository.Sessions, session => Assert.NotNull(session.EndedAt));
    }

    [Fact]
    public void CloseExpiredSessions_TwoSessionsOfOneAccount_RecordsBoth()
    {
        Account account = AddAccount();
        AddExpiredSession(account);
        AddExpiredSession(account);

        _expiryService.CloseExpiredSessions(_now);

        Assert.Equal(TwoRecords, _unitOfWork.AccessLogRepository.AccessLogs.Count);
    }

    [Fact]
    public void CloseExpiredSessions_ActiveSessionOfTheSameAccount_StaysOpen()
    {
        Account account = AddAccount();
        AddExpiredSession(account);
        Session activeSession = AddSession(account, _activeSessionStart);

        _expiryService.CloseExpiredSessions(_now);

        Assert.True(activeSession.IsActiveAt(_now));
    }

    [Fact]
    public void CloseExpiredSessions_ExpiredAndActiveSessions_ClosesOnlyTheExpiredChannel()
    {
        Account account = AddAccount();
        FakeSessions.AssignSessionId(AddExpiredSession(account), ExpiredSessionId);
        FakeSessions.AssignSessionId(AddSession(account, _activeSessionStart), ActiveSessionId);

        _expiryService.CloseExpiredSessions(_now);

        _sessionChannelCloser.Received(1).CloseSessionChannels(
            Arg.Is<IReadOnlyCollection<int>>(sessionIds => sessionIds.SequenceEqual(_expiredSessionOnly)));
    }

    [Fact]
    public void CloseExpiredSessions_ExpiredSession_ClosesItsChannelOnceTheClosureIsSaved()
    {
        AddExpiredSession(AddAccount());
        _sessionChannelCloser
            .When(channelCloser => channelCloser.CloseSessionChannels(Arg.Any<IReadOnlyCollection<int>>()))
            .Do(RecordSaveCount);

        _expiryService.CloseExpiredSessions(_now);

        Assert.Equal(OneSave, _saveCountWhenClosing);
    }

    [Fact]
    public void CloseExpiredSessions_ClosureNotSaved_KeepsTheChannels()
    {
        AddExpiredSession(AddAccount());
        _unitOfWork.SaveFailure = new ConcurrentChangeException();
        Action closeExpiredSessions = () => _expiryService.CloseExpiredSessions(_now);

        _ = Record.Exception(closeExpiredSessions);

        _sessionChannelCloser.DidNotReceiveWithAnyArgs().CloseSessionChannels(default!);
    }

    [Fact]
    public void CloseExpiredSessions_TwoExpiredSessions_SavesOnce()
    {
        FakeSessions.AssignSessionId(AddExpiredSession(AddAccount()), ExpiredSessionId);
        FakeSessions.AssignSessionId(AddExpiredSession(AddOtherAccount()), SecondExpiredSessionId);

        _expiryService.CloseExpiredSessions(_now);

        Assert.Equal(OneSave, _unitOfWork.SaveCount);
    }

    [Fact]
    public void CloseExpiredSessions_NoExpiredSession_SavesNothing()
    {
        AddSession(AddAccount(), _activeSessionStart);

        _expiryService.CloseExpiredSessions(_now);

        Assert.Equal(NoSaves, _unitOfWork.SaveCount);
    }

    private Account AddAccount()
    {
        Account account = AccountSampleFactory.CreatePending(Nickname, Email);
        FakeAccounts.AssignAccountId(account, AccountId);
        _unitOfWork.AccountRepository.AddAccount(account);
        return account;
    }

    private Account AddOtherAccount()
    {
        Account account = AccountSampleFactory.CreatePendingWithFriendCode(OtherNickname, OtherEmail, OtherFriendCode);
        FakeAccounts.AssignAccountId(account, OtherAccountId);
        _unitOfWork.AccountRepository.AddAccount(account);
        return account;
    }

    private Session AddExpiredSession(Account account)
    {
        return AddSession(account, _expiredSessionStart);
    }

    private Session AddSession(Account account, DateTime startedAt)
    {
        var session = new Session(account.AccountId, _tokenHash, startedAt, _connection);
        _unitOfWork.SessionRepository.Add(session);
        return session;
    }

    private void RecordSaveCount(CallInfo call)
    {
        _saveCountWhenClosing = _unitOfWork.SaveCount;
    }
}
