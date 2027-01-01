using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Accounts;
using Bastion.Domain.Auditing;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Accounts.Passwords;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Mail;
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
    private const string OtherPassword = "Muralla#88";
    private const string WeakPassword = "short";
    private const string OtherSessionToken = "session-of-marta-on-the-laptop";
    private const string PasswordWithNickname = Nickname + "#A1";
    private const string PasswordWithEmail = "A1#" + Email;
    private const int GuestNumber = 4821;
    private const string GuestFriendCode = "GST4K2";
    private const int FailuresBeforeLock = 2;
    private const int FailuresThatLock = 3;
    private const byte OneFailure = 1;
    private const int TwoOtherSessions = 2;
    private const int SessionAgeHours = 1;
    private const int CurrentSessionId = 76;
    private const int OtherSessionId = 77;
    private const int CheckAndChangeTransactions = 2;
    private const int OneRecord = 1;
    private const int AssignedAccountId = 7;
    private const int OneOpenSession = 1;

    private static readonly DateTime _now = new(2026, 11, 29, 18, 0, 0, DateTimeKind.Utc);
    private static readonly ClientConnection _connection = new("10.0.0.7", "device-1", "0.1.0");

    private static readonly SessionAttempt _attempt = new(
        FakeSessionTokenGenerator.Token,
        _connection,
        _now);

    private static readonly PasswordChange _change = new(Password, NewPassword);
    private static readonly DateTime _yesterday = _now.AddHours(-Session.MaximumLifetimeHours);
    private static readonly byte[] _salt = [9];
    private static readonly byte[] _otherTokenHash = [4, 5, 6];
    private static readonly byte[] _thirdTokenHash = [7];
    private static readonly byte[] _codeHash = [3];
    private static readonly int[] _otherSessionOnly = [OtherSessionId];

    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeSessionVerifier _sessionVerifier = new();
    private readonly ISessionChannelCloser _sessionChannelCloser = Substitute.For<ISessionChannelCloser>();
    private readonly IVerificationEmailSender _emailSender = Substitute.For<IVerificationEmailSender>();
    private readonly PasswordChangeService _passwordChangeService;
    private int _transactionCountWhenClosing;
    private int _transactionCountWhenSending;
    private int _lockCount;
    private int _openSessionCountWhenSaving;
    private byte[]? _passwordHashWhenSaving;
    private VerificationStatus _codeStatusWhenSaving;

    public TestPasswordChangeService()
    {
        var passwordHasher = new FakePasswordHasher();
        var tokenGenerator = new FakeSessionTokenGenerator();
        var passwordVerifier = new PasswordVerifier(_unitOfWork, passwordHasher, _sessionChannelCloser);
        var noticeSender = new AccountNoticeSender(_emailSender);
        _passwordChangeService = new PasswordChangeService(
            _unitOfWork,
            _sessionVerifier,
            passwordHasher,
            passwordVerifier,
            tokenGenerator,
            _sessionChannelCloser,
            noticeSender);
    }

    [Fact]
    public void ChangePassword_RightPassword_SavesTheNewPassword()
    {
        Account account = AddActiveAccount();

        _passwordChangeService.ChangePassword(_attempt, _change);

        Assert.Equal(FakePasswordHasher.ComputeHash(NewPassword), account.PasswordHash);
    }

    [Fact]
    public void ChangePassword_RightPassword_SavesTheNewSalt()
    {
        Account account = AddActiveAccount();

        _passwordChangeService.ChangePassword(_attempt, _change);

        Assert.NotEqual(_salt, account.PasswordSalt);
    }

    [Fact]
    public void ChangePassword_ExpiredSession_IsNotCounted()
    {
        Account account = AddActiveAccount();
        var expiredSession = new Session(account.AccountId, _otherTokenHash, _yesterday, _connection);
        _unitOfWork.SessionRepository.Add(expiredSession);

        int closedSessionCount = _passwordChangeService.ChangePassword(_attempt, _change);

        Assert.Equal(0, closedSessionCount);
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
    public void ChangePassword_OtherSession_ClosesItsChannelAfterTheTransaction()
    {
        Account account = AddActiveAccount();
        AddSession(account, _otherTokenHash);
        _sessionChannelCloser
            .When(channelCloser => channelCloser.CloseSessionChannels(Arg.Any<IReadOnlyCollection<int>>()))
            .Do(RecordTransactionCount);

        _passwordChangeService.ChangePassword(_attempt, _change);

        Assert.Equal(CheckAndChangeTransactions, _transactionCountWhenClosing);
    }

    [Fact]
    public void ChangePassword_OtherSession_ClosesItsChannelBeforeTheEmail()
    {
        Account account = AddActiveAccount();
        AddSession(account, _otherTokenHash);

        _passwordChangeService.ChangePassword(_attempt, _change);

        Received.InOrder(CloseChannelsAndThenSendTheEmail);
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

    [Theory]
    [InlineData(VerificationPurpose.TwoFactor)]
    [InlineData(VerificationPurpose.EmailCode)]
    public void ChangePassword_PendingSecondFactor_InvalidatesIt(VerificationPurpose purpose)
    {
        Account account = AddActiveAccount();
        DateTime expiresAt = _now.AddHours(SessionAgeHours);
        var pendingStep = new VerificationCode(account.AccountId, purpose, _codeHash, _now, expiresAt);
        _unitOfWork.VerificationCodeRepository.Add(pendingStep);

        _passwordChangeService.ChangePassword(_attempt, _change);

        Assert.Equal(VerificationStatus.Invalidated, pendingStep.Status);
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
    public void ChangePassword_RightPassword_SavesTheChangeWithItsRecord()
    {
        AddActiveAccount();

        _passwordChangeService.ChangePassword(_attempt, _change);

        Assert.Equal(OneRecord, _unitOfWork.CommittedRecordCount);
    }

    [Fact]
    public void ChangePassword_RightPassword_SetsTheNewPasswordBeforeSaving()
    {
        AddActiveAccount();
        _unitOfWork.WhenSaving = RecordPasswordWhenSaving;

        _passwordChangeService.ChangePassword(_attempt, _change);

        Assert.Equal(FakePasswordHasher.ComputeHash(NewPassword), _passwordHashWhenSaving);
    }

    [Fact]
    public void ChangePassword_OtherSession_ClosesItBeforeSaving()
    {
        Account account = AddActiveAccount();
        AddSession(account, _otherTokenHash);
        _unitOfWork.WhenSaving = CountOpenSessionsWhenSaving;

        _passwordChangeService.ChangePassword(_attempt, _change);

        Assert.Equal(OneOpenSession, _openSessionCountWhenSaving);
    }

    [Fact]
    public void ChangePassword_PendingCode_InvalidatesItBeforeSaving()
    {
        Account account = AddActiveAccount();
        var pendingCode = VerificationCode.IssueForRegistration(account.AccountId, _codeHash, _now);
        _unitOfWork.VerificationCodeRepository.Add(pendingCode);
        _unitOfWork.WhenSaving = RecordCodeStatusWhenSaving;

        _passwordChangeService.ChangePassword(_attempt, _change);

        Assert.Equal(VerificationStatus.Invalidated, _codeStatusWhenSaving);
    }

    [Fact]
    public void ChangePassword_ChangedElsewhereMeanwhile_ClosesNoChannel()
    {
        Account account = AddActiveAccount();
        AddSession(account, _otherTokenHash);
        _unitOfWork.AccountRepository.ChangeWhileWaiting = ReplacePasswordAfterTheCheck;
        Action changePassword = () => _passwordChangeService.ChangePassword(_attempt, _change);

        _ = Record.Exception(changePassword);

        _sessionChannelCloser.DidNotReceiveWithAnyArgs().CloseSessionChannels(default!);
    }

    [Fact]
    public void ChangePassword_RightPassword_TellsTheOwnerByEmail()
    {
        AddActiveAccount();

        _passwordChangeService.ChangePassword(_attempt, _change);

        _emailSender.Received(1).Send(Arg.Is<VerificationEmail>(
            email => email.Kind == VerificationEmailKind.PasswordChangedNotice && email.Recipient == Email));
    }

    [Fact]
    public void ChangePassword_RightPassword_SendsTheEmailAfterTheTransaction()
    {
        AddActiveAccount();
        _emailSender
            .When(emailSender => emailSender.Send(Arg.Any<VerificationEmail>()))
            .Do(RecordTransactionCountWhenSending);

        _passwordChangeService.ChangePassword(_attempt, _change);

        Assert.Equal(CheckAndChangeTransactions, _transactionCountWhenSending);
    }

    [Fact]
    public void ChangePassword_EmailFails_KeepsTheNewPassword()
    {
        Account account = AddActiveAccount();
        _emailSender
            .When(emailSender => emailSender.Send(Arg.Any<VerificationEmail>()))
            .Throw(new VerificationEmailException());

        _passwordChangeService.ChangePassword(_attempt, _change);

        Assert.Equal(FakePasswordHasher.ComputeHash(NewPassword), account.PasswordHash);
    }

    [Fact]
    public void ChangePassword_WrongPassword_SendsNoEmail()
    {
        AddActiveAccount();
        var change = new PasswordChange(WrongPassword, NewPassword);
        Action changePassword = () => _passwordChangeService.ChangePassword(_attempt, change);

        _ = Record.Exception(changePassword);

        _emailSender.DidNotReceiveWithAnyArgs().Send(default!);
    }

    [Fact]
    public void ChangePassword_ChangedElsewhereMeanwhile_SendsNoEmail()
    {
        AddActiveAccount();
        _unitOfWork.AccountRepository.ChangeWhileWaiting = ReplacePasswordAfterTheCheck;
        Action changePassword = () => _passwordChangeService.ChangePassword(_attempt, _change);

        _ = Record.Exception(changePassword);

        _emailSender.DidNotReceiveWithAnyArgs().Send(default!);
    }

    [Fact]
    public void ChangePassword_LanguageChangedMeanwhile_WritesTheEmailInTheNewLanguage()
    {
        AddActiveAccount();
        _unitOfWork.AccountRepository.ChangeWhileWaiting = SwitchToSpanish;

        _passwordChangeService.ChangePassword(_attempt, _change);

        _emailSender.Received(1).Send(Arg.Is<VerificationEmail>(
            email => email.Language == AccountPolicy.SpanishLanguageCode));
    }

    [Fact]
    public void ChangePassword_ChangedElsewhereMeanwhile_AsksForAnotherCheck()
    {
        AddActiveAccount();
        _unitOfWork.AccountRepository.ChangeWhileWaiting = ReplacePasswordAfterTheCheck;

        Action changePassword = () => _passwordChangeService.ChangePassword(_attempt, _change);

        Assert.Throws<ConcurrentChangeException>(changePassword);
    }

    [Fact]
    public void ChangePassword_LockedElsewhereMeanwhile_AsksForAnotherCheck()
    {
        AddActiveAccount();
        _unitOfWork.AccountRepository.ChangeWhileWaiting = LockAccountAfterTheCheck;

        Action changePassword = () => _passwordChangeService.ChangePassword(_attempt, _change);

        Assert.Throws<ConcurrentChangeException>(changePassword);
    }

    [Fact]
    public void ChangePassword_LockedElsewhereMeanwhile_KeepsThePassword()
    {
        Account account = AddActiveAccount();
        _unitOfWork.AccountRepository.ChangeWhileWaiting = LockAccountAfterTheCheck;
        Action changePassword = () => _passwordChangeService.ChangePassword(_attempt, _change);

        _ = Record.Exception(changePassword);

        Assert.Equal(FakePasswordHasher.ComputeHash(Password), account.PasswordHash);
    }

    [Fact]
    public void ChangePassword_LockedElsewhereAndTriedAgain_SaysTheAccountIsLocked()
    {
        AddActiveAccount();
        _unitOfWork.AccountRepository.ChangeWhileWaiting = LockAccountAfterTheCheck;
        var changeRetry = new ConcurrentChangeRetry(_unitOfWork);
        Func<int> changePassword = () => _passwordChangeService.ChangePassword(_attempt, _change);

        Action changeWithRetry = () => changeRetry.Run(changePassword);

        Assert.Throws<AccountRestrictedException>(changeWithRetry);
    }

    [Fact]
    public void ChangePassword_ChangedElsewhereMeanwhile_KeepsTheOtherPassword()
    {
        Account account = AddActiveAccount();
        _unitOfWork.AccountRepository.ChangeWhileWaiting = ReplacePasswordAfterTheCheck;
        Action changePassword = () => _passwordChangeService.ChangePassword(_attempt, _change);

        _ = Record.Exception(changePassword);

        Assert.Equal(FakePasswordHasher.ComputeHash(OtherPassword), account.PasswordHash);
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

    [Theory]
    [InlineData(Password)]
    [InlineData(WeakPassword)]
    public void ChangePassword_NewPasswordTurnedDown_RecordsTheRejection(string newPassword)
    {
        AddActiveAccount();
        var change = new PasswordChange(Password, newPassword);
        Action changePassword = () => _passwordChangeService.ChangePassword(_attempt, change);

        _ = Record.Exception(changePassword);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[0];
        Assert.Equal(AccessLogResult.PasswordChangeRejected, accessLog.Result);
    }

    [Fact]
    public void ChangePassword_SamePassword_RecordsWhoseAccountItWas()
    {
        AddActiveAccount();
        var change = new PasswordChange(Password, Password);
        Action changePassword = () => _passwordChangeService.ChangePassword(_attempt, change);

        _ = Record.Exception(changePassword);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[0];
        Assert.Equal(AssignedAccountId, accessLog.AccountId);
    }

    [Theory]
    [InlineData(Password)]
    [InlineData(WeakPassword)]
    public void ChangePassword_NewPasswordTurnedDown_SavesTheRecord(string newPassword)
    {
        AddActiveAccount();
        var change = new PasswordChange(Password, newPassword);
        Action changePassword = () => _passwordChangeService.ChangePassword(_attempt, change);

        _ = Record.Exception(changePassword);

        Assert.Equal(OneRecord, _unitOfWork.SavedRecordCount);
    }

    [Fact]
    public void ChangePassword_WrongPasswordAndWeakNewOne_RecordsOnlyTheWrongPassword()
    {
        AddActiveAccount();
        var change = new PasswordChange(WrongPassword, WeakPassword);
        Action changePassword = () => _passwordChangeService.ChangePassword(_attempt, change);

        _ = Record.Exception(changePassword);

        IEnumerable<AccessLogResult> results = _unitOfWork.AccessLogRepository.AccessLogs
            .Select(accessLog => accessLog.Result);
        Assert.Equal([AccessLogResult.WrongPassword], results);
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
    public void ChangePassword_PasswordWithEmail_ThrowsPolicyNotMet()
    {
        AddActiveAccount();
        var change = new PasswordChange(Password, PasswordWithEmail);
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

    private void RecordTransactionCount(CallInfo channelClosing)
    {
        _transactionCountWhenClosing = _unitOfWork.CompletedTransactionCount;
    }

    private void RecordPasswordWhenSaving()
    {
        Account account = _unitOfWork.AccountRepository.FindByNickname(Nickname).GetValue();
        _passwordHashWhenSaving = account.PasswordHash;
    }

    private void CountOpenSessionsWhenSaving()
    {
        _openSessionCountWhenSaving = _unitOfWork.SessionRepository.Sessions.Count(session => session.IsActiveAt(_now));
    }

    private void RecordCodeStatusWhenSaving()
    {
        _codeStatusWhenSaving = _unitOfWork.VerificationCodeRepository.VerificationCodes[0].Status;
    }

    private void RecordTransactionCountWhenSending(CallInfo emailSending)
    {
        _transactionCountWhenSending = _unitOfWork.CompletedTransactionCount;
    }

    private void ReplacePasswordAfterTheCheck(Account account)
    {
        _lockCount++;
        if (_lockCount == CheckAndChangeTransactions)
        {
            byte[] passwordHash = FakePasswordHasher.ComputeHash(OtherPassword);
            account.ChangePassword(passwordHash, _salt);
        }
    }

    private void LockAccountAfterTheCheck(Account account)
    {
        _lockCount++;
        if (_lockCount == CheckAndChangeTransactions)
        {
            RecordFailures(account, FailuresThatLock);
        }
    }

    private void CloseChannelsAndThenSendTheEmail()
    {
        _sessionChannelCloser.CloseSessionChannels(Arg.Any<IReadOnlyCollection<int>>());
        _emailSender.Send(Arg.Any<VerificationEmail>());
    }

    private static void SwitchToSpanish(Account account)
    {
        account.ChangePreferredLanguage(AccountPolicy.SpanishLanguageCode);
    }

    private Account AddActiveAccount()
    {
        Account account = AccountSampleFactory.CreatePending(Nickname, Email);
        byte[] passwordHash = FakePasswordHasher.ComputeHash(Password);
        account.ChangePassword(passwordHash, _salt);
        account.Activate();
        FakeAccounts.AssignAccountId(account, AssignedAccountId);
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
