using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Accounts;
using Bastion.Domain.Auditing;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Accounts.Passwords;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Application.Tests.Fakes;
using NSubstitute;
using NSubstitute.Core;
using Xunit;

namespace Bastion.Server.Application.Tests.Accounts;

public sealed class TestPasswordChangeService
{
    private const string Nickname = "marta_muros";
    private const string Email = "marta@example.com";
    private const string Password = "Secret#2026";
    private const string NewPassword = "Laberinto#77";
    private const string WrongPassword = "Wrong#2026";
    private const string WeakPassword = "short";
    private const string OtherSessionToken = "session-of-marta-on-the-laptop";
    private const string PasswordWithNickname = Nickname + "#A1";
    private const int GuestNumber = 4821;
    private const string GuestFriendCode = "GST4K2";
    private const int ChangeAndAccessLogSaves = 2;
    private const int FailuresBeforeLock = 2;
    private const int FailuresThatLock = 3;
    private const byte OneFailure = 1;
    private const int TwoOtherSessions = 2;
    private const int SessionAgeHours = 1;
    private const int CurrentSessionId = 76;
    private const int OtherSessionId = 77;
    private const int OneSave = 1;

    private static readonly DateTime _now = new(2026, 11, 29, 18, 0, 0, DateTimeKind.Utc);
    private static readonly ClientConnection _connection = new("10.0.0.7", "device-1", "0.1.0");

    private static readonly SessionAttempt _attempt = new(
        FakeSessionTokenGenerator.Token,
        _connection,
        _now);

    private static readonly PasswordChange _change = new(Password, NewPassword);
    private static readonly byte[] _salt = [9];
    private static readonly byte[] _otherTokenHash = [4, 5, 6];
    private static readonly byte[] _thirdTokenHash = [7];
    private static readonly byte[] _codeHash = [3];
    private static readonly int[] _otherSessionOnly = [OtherSessionId];

    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeSessionVerifier _sessionVerifier = new();
    private readonly ISessionChannelCloser _sessionChannelCloser = Substitute.For<ISessionChannelCloser>();
    private readonly PasswordChangeService _passwordChangeService;
    private int _saveCountWhenClosing;

    public TestPasswordChangeService()
    {
        var passwordHasher = new FakePasswordHasher();
        var tokenGenerator = new FakeSessionTokenGenerator();
        var passwordVerifier = new PasswordVerifier(_unitOfWork, passwordHasher, _sessionChannelCloser);
        _passwordChangeService = new PasswordChangeService(
            _unitOfWork,
            _sessionVerifier,
            passwordHasher,
            passwordVerifier,
            tokenGenerator,
            _sessionChannelCloser);
    }

    [Fact]
    public void ChangePassword_RightPassword_SavesTheNewPassword()
    {
        Account account = AddActiveAccount();

        _passwordChangeService.ChangePassword(_attempt, _change);

        Assert.Equal(FakePasswordHasher.ComputeHash(NewPassword), account.PasswordHash);
    }

    [Fact]
    public void ChangePassword_RightPassword_ClosesTheOtherSession()
    {
        Account account = AddActiveAccount();
        Session otherSession = AddSession(account, _otherTokenHash);

        _passwordChangeService.ChangePassword(_attempt, _change);

        Assert.Equal(SessionCloseReason.CredentialsChanged, otherSession.CloseReason);
    }

    [Fact]
    public void ChangePassword_RightPassword_KeepsTheCurrentSessionOpen()
    {
        Account account = AddActiveAccount();
        AddSession(account, _otherTokenHash);
        Session currentSession = _unitOfWork.SessionRepository.Sessions[0];

        _passwordChangeService.ChangePassword(_attempt, _change);

        Assert.True(currentSession.IsActiveAt(_now));
    }

    [Fact]
    public void ChangePassword_OtherSession_ClosesOnlyItsChannel()
    {
        Account account = AddActiveAccount();
        Session otherSession = AddSession(account, _otherTokenHash);
        FakeSessions.AssignSessionId(otherSession, OtherSessionId);

        _passwordChangeService.ChangePassword(_attempt, _change);

        _sessionChannelCloser.Received(1).CloseSessionChannels(
            Arg.Is<IReadOnlyCollection<int>>(sessionIds => sessionIds.SequenceEqual(_otherSessionOnly)));
    }

    [Fact]
    public void ChangePassword_OtherSession_ClosesItsChannelOnceTheChangeIsSaved()
    {
        Account account = AddActiveAccount();
        AddSession(account, _otherTokenHash);
        _sessionChannelCloser
            .When(channelCloser => channelCloser.CloseSessionChannels(Arg.Any<IReadOnlyCollection<int>>()))
            .Do(RecordSaveCount);

        _passwordChangeService.ChangePassword(_attempt, _change);

        Assert.Equal(OneSave, _saveCountWhenClosing);
    }

    [Fact]
    public void ChangePassword_WrongPassword_ClosesNoChannel()
    {
        Account account = AddActiveAccount();
        AddSession(account, _otherTokenHash);
        var wrongChange = new PasswordChange(WrongPassword, NewPassword);
        Action changePassword = () => _passwordChangeService.ChangePassword(_attempt, wrongChange);

        _ = Record.Exception(changePassword);

        _sessionChannelCloser.DidNotReceiveWithAnyArgs().CloseSessionChannels(default!);
    }

    [Fact]
    public void ChangePassword_TwoOtherSessions_ReturnsTwo()
    {
        Account account = AddActiveAccount();
        AddSession(account, _otherTokenHash);
        AddSession(account, _thirdTokenHash);

        int closedSessionCount = _passwordChangeService.ChangePassword(_attempt, _change);

        Assert.Equal(TwoOtherSessions, closedSessionCount);
    }

    [Fact]
    public void ChangePassword_PendingCode_InvalidatesIt()
    {
        Account account = AddActiveAccount();
        var pendingCode = VerificationCode.IssueForRegistration(account.AccountId, _codeHash, _now);
        _unitOfWork.VerificationCodeRepository.Add(pendingCode);

        _passwordChangeService.ChangePassword(_attempt, _change);

        Assert.Equal(VerificationStatus.Invalidated, pendingCode.Status);
    }

    [Fact]
    public void ChangePassword_RightPassword_RecordsPasswordChanged()
    {
        AddActiveAccount();

        _passwordChangeService.ChangePassword(_attempt, _change);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[0];
        Assert.Equal(AccessLogResult.PasswordChanged, accessLog.Result);
    }

    [Fact]
    public void ChangePassword_RightPassword_SavesChangeAndAccessLogSeparately()
    {
        AddActiveAccount();

        _passwordChangeService.ChangePassword(_attempt, _change);

        Assert.Equal(ChangeAndAccessLogSaves, _unitOfWork.SaveCount);
    }

    [Fact]
    public void ChangePassword_WrongPassword_ThrowsWrongPassword()
    {
        AddActiveAccount();
        var change = new PasswordChange(WrongPassword, NewPassword);
        Action changePassword = () => _passwordChangeService.ChangePassword(_attempt, change);

        Exception? exception = Record.Exception(changePassword);

        var rejection = exception as PasswordChangeRejectedException;
        Assert.Equal(PasswordChangeRejection.WrongPassword, rejection?.Rejection);
    }

    [Fact]
    public void ChangePassword_WrongPassword_CountsAFailedAttempt()
    {
        Account account = AddActiveAccount();
        var change = new PasswordChange(WrongPassword, NewPassword);
        Action changePassword = () => _passwordChangeService.ChangePassword(_attempt, change);

        _ = Record.Exception(changePassword);

        Assert.Equal(OneFailure, account.FailedLoginCount);
    }

    [Fact]
    public void ChangePassword_WrongPassword_KeepsTheOldPassword()
    {
        Account account = AddActiveAccount();
        var change = new PasswordChange(WrongPassword, NewPassword);
        Action changePassword = () => _passwordChangeService.ChangePassword(_attempt, change);

        _ = Record.Exception(changePassword);

        Assert.Equal(FakePasswordHasher.ComputeHash(Password), account.PasswordHash);
    }

    [Fact]
    public void ChangePassword_WrongPasswordThatLocks_SaysTooManyAttempts()
    {
        Account account = AddActiveAccount();
        RecordFailures(account, FailuresBeforeLock);
        var change = new PasswordChange(WrongPassword, NewPassword);
        Action changePassword = () => _passwordChangeService.ChangePassword(_attempt, change);

        Exception? exception = Record.Exception(changePassword);

        var restriction = exception as AccountRestrictedException;
        Assert.Equal(AccountRestriction.TooManyAttempts, restriction?.Restriction);
    }

    [Fact]
    public void ChangePassword_WrongPasswordThatLocks_ClosesTheCurrentSession()
    {
        Account account = AddActiveAccount();
        RecordFailures(account, FailuresBeforeLock);
        Session currentSession = _unitOfWork.SessionRepository.Sessions[0];
        var change = new PasswordChange(WrongPassword, NewPassword);
        Action changePassword = () => _passwordChangeService.ChangePassword(_attempt, change);

        _ = Record.Exception(changePassword);

        Assert.Equal(SessionCloseReason.CredentialsChanged, currentSession.CloseReason);
    }

    [Fact]
    public void ChangePassword_LockedAccount_KeepsTheCurrentSessionOpen()
    {
        Account account = AddActiveAccount();
        RecordFailures(account, FailuresThatLock);
        Session currentSession = _unitOfWork.SessionRepository.Sessions[0];
        Action changePassword = () => _passwordChangeService.ChangePassword(_attempt, _change);

        _ = Record.Exception(changePassword);

        Assert.True(currentSession.IsActiveAt(_now));
    }

    [Fact]
    public void ChangePassword_LockedAccount_ThrowsAccountLocked()
    {
        Account account = AddActiveAccount();
        RecordFailures(account, FailuresThatLock);
        Action changePassword = () => _passwordChangeService.ChangePassword(_attempt, _change);

        Exception? exception = Record.Exception(changePassword);

        var restriction = exception as AccountRestrictedException;
        Assert.Equal(AccountRestriction.Locked, restriction?.Restriction);
    }

    [Fact]
    public void ChangePassword_LockedAccount_RecordsAccountLocked()
    {
        Account account = AddActiveAccount();
        RecordFailures(account, FailuresThatLock);
        Action changePassword = () => _passwordChangeService.ChangePassword(_attempt, _change);

        _ = Record.Exception(changePassword);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[0];
        Assert.Equal(AccessLogResult.AccountLocked, accessLog.Result);
    }

    [Fact]
    public void ChangePassword_SamePassword_ThrowsSamePassword()
    {
        AddActiveAccount();
        var change = new PasswordChange(Password, Password);
        Action changePassword = () => _passwordChangeService.ChangePassword(_attempt, change);

        Exception? exception = Record.Exception(changePassword);

        var rejection = exception as PasswordChangeRejectedException;
        Assert.Equal(PasswordChangeRejection.SamePassword, rejection?.Rejection);
    }

    [Fact]
    public void ChangePassword_WeakPassword_ThrowsPolicyNotMet()
    {
        AddActiveAccount();
        var change = new PasswordChange(Password, WeakPassword);
        Action changePassword = () => _passwordChangeService.ChangePassword(_attempt, change);

        Exception? exception = Record.Exception(changePassword);

        var rejection = exception as PasswordChangeRejectedException;
        Assert.Equal(PasswordChangeRejection.PolicyNotMet, rejection?.Rejection);
    }

    [Fact]
    public void ChangePassword_PasswordWithNickname_ThrowsPolicyNotMet()
    {
        AddActiveAccount();
        var change = new PasswordChange(Password, PasswordWithNickname);
        Action changePassword = () => _passwordChangeService.ChangePassword(_attempt, change);

        Exception? exception = Record.Exception(changePassword);

        var rejection = exception as PasswordChangeRejectedException;
        Assert.Equal(PasswordChangeRejection.PolicyNotMet, rejection?.Rejection);
    }

    [Fact]
    public void ChangePassword_GuestAccount_ThrowsGuestAccount()
    {
        var guest = Account.CreateGuest(GuestNumber, GuestFriendCode, _now);
        _unitOfWork.AccountRepository.AddAccount(guest);
        var guestPlayer = new ConnectedPlayer(guest.AccountId, guest.Nickname);
        _sessionVerifier.Add(FakeSessionTokenGenerator.Token, guestPlayer);
        Action changePassword = () => _passwordChangeService.ChangePassword(_attempt, _change);

        Exception? exception = Record.Exception(changePassword);

        var rejection = exception as PasswordChangeRejectedException;
        Assert.Equal(PasswordChangeRejection.GuestAccount, rejection?.Rejection);
    }

    [Fact]
    public void ChangePassword_UnknownSession_ThrowsInvalidSessionException()
    {
        AddActiveAccount();
        var unknownAttempt = new SessionAttempt(OtherSessionToken, _connection, _now);

        Action changePassword = () => _passwordChangeService.ChangePassword(unknownAttempt, _change);

        Assert.Throws<InvalidSessionException>(changePassword);
    }

    private void RecordSaveCount(CallInfo channelClosing)
    {
        _saveCountWhenClosing = _unitOfWork.SaveCount;
    }

    private Account AddActiveAccount()
    {
        Account account = AccountSampleFactory.CreatePending(Nickname, Email);
        byte[] passwordHash = FakePasswordHasher.ComputeHash(Password);
        account.ChangePassword(passwordHash, _salt);
        account.Activate();
        _unitOfWork.AccountRepository.AddAccount(account);
        var player = new ConnectedPlayer(account.AccountId, Nickname);
        _sessionVerifier.Add(FakeSessionTokenGenerator.Token, player);
        var tokenGenerator = new FakeSessionTokenGenerator();
        byte[] currentTokenHash = tokenGenerator.Hash(FakeSessionTokenGenerator.Token);
        Session currentSession = AddSession(account, currentTokenHash);
        FakeSessions.AssignSessionId(currentSession, CurrentSessionId);
        return account;
    }

    private Session AddSession(Account account, byte[] tokenHash)
    {
        var session = new Session(account.AccountId, tokenHash, _now.AddHours(-SessionAgeHours), _connection);
        _unitOfWork.SessionRepository.Add(session);
        return session;
    }

    private static void RecordFailures(Account account, int failureCount)
    {
        for (int failureIndex = 0; failureIndex < failureCount; failureIndex++)
        {
            account.RecordFailedLogin(_now);
        }
    }
}
