using System;
using System.Linq;
using Bastion.Domain.Accounts;
using Bastion.Domain.Auditing;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Accounts.Passwords;
using Bastion.Server.Application.Accounts.TwoFactor;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Mail;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Application.Tests.Fakes;
using NSubstitute;
using NSubstitute.Core;
using Xunit;

namespace Bastion.Server.Application.Tests.Accounts;

public sealed class TestTwoFactorSettingsService
{
    private const string Nickname = "marta_muros";
    private const string Email = "marta@example.com";
    private const string Password = "Secret#2026";
    private const string WrongPassword = "Wrong#1";
    private const string WrongCode = "000000";
    private const string SessionToken = "session-of-marta";
    private const string UnknownSessionToken = "nobody-session";
    private const string GuestToken = "guest-token";
    private const long EarlierTimeStep = FakeTwoFactorProvider.ValidCodeTimeStep - 10;
    private const byte OneFailure = 1;
    private const int FailuresThatLock = 3;
    private const int WrongCodesThatLock = 9;
    private const int WrongCodesInAStep = 3;
    private const string EmailCode = FakeVerificationCodeGenerator.Code;
    private const int OtherAccountId = 99;
    private const int VerificationMinutes = 5;
    private const int CheckAndStepLocks = 2;
    private const string UnknownVerificationToken = "token-of-an-earlier-step";
    private const string OtherPassword = "Other#2026";

    private static readonly DateTime _now = new(2026, 11, 27, 18, 0, 0, DateTimeKind.Utc);
    private static readonly ClientConnection _connection = new("10.0.0.7", "device-1", "0.1.0");
    private static readonly SessionAttempt _sessionAttempt = new(SessionToken, _connection, _now);
    private static readonly SessionAttempt _unknownSessionAttempt = new(UnknownSessionToken, _connection, _now);
    private static readonly SessionAttempt _guestAttempt = new(GuestToken, _connection, _now);
    private static readonly byte[] _salt = [9];
    private static readonly byte[] _sessionTokenHash = [4, 5, 6];
    private static readonly byte[] _keyOfAnotherDevice = [7, 8, 9];
    private static readonly byte[] _verificationTokenHash = new FakeSessionTokenGenerator().Generate().TokenHash;

    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeSessionVerifier _sessionVerifier = new();
    private readonly IVerificationEmailSender _emailSender = Substitute.For<IVerificationEmailSender>();
    private readonly TwoFactorSettingsService _twoFactorSettingsService;
    private int _savesBeforeNotice;
    private int _lockCount;

    public TestTwoFactorSettingsService()
    {
        var passwordHasher = new FakePasswordHasher();
        var tokenGenerator = new FakeSessionTokenGenerator();
        var twoFactorProvider = new FakeTwoFactorProvider();
        var codeGenerator = new FakeVerificationCodeGenerator();
        ISessionChannelCloser sessionChannelCloser = Substitute.For<ISessionChannelCloser>();
        var twoFactorVerifier = new TwoFactorVerifier(
            _unitOfWork,
            tokenGenerator,
            twoFactorProvider,
            codeGenerator,
            _emailSender,
            new ConcurrentChangeRetry(_unitOfWork),
            sessionChannelCloser);
        var passwordVerifier = new PasswordVerifier(_unitOfWork, passwordHasher, sessionChannelCloser);
        var noticeSender = new AccountNoticeSender(_emailSender);
        _twoFactorSettingsService = new TwoFactorSettingsService(
            _unitOfWork,
            _sessionVerifier,
            passwordVerifier,
            twoFactorVerifier,
            noticeSender);
    }

    [Fact]
    public void IsTwoFactorEnabled_TwoFactorAccount_ReturnsTrue()
    {
        AddTwoFactorAccount();

        bool isEnabled = _twoFactorSettingsService.IsTwoFactorEnabled(SessionToken, _now);

        Assert.True(isEnabled);
    }

    [Fact]
    public void IsTwoFactorEnabled_GuestSession_ThrowsGuestAccountException()
    {
        _sessionVerifier.AddGuest(GuestToken);
        Action isTwoFactorEnabled = () => _twoFactorSettingsService.IsTwoFactorEnabled(GuestToken, _now);

        Assert.Throws<GuestAccountException>(isTwoFactorEnabled);
    }

    [Fact]
    public void StartEnablingTwoFactor_RightPassword_ReturnsTheSetupUri()
    {
        AddActiveAccount();

        AuthenticatorSetup setup = _twoFactorSettingsService.StartEnablingTwoFactor(_sessionAttempt, Password);

        Assert.Equal(FakeTwoFactorProvider.SetupUri, setup.SetupUri);
    }

    [Fact]
    public void StartEnablingTwoFactor_RightPassword_KeepsTheSecondFactorOff()
    {
        Account account = AddActiveAccount();

        _twoFactorSettingsService.StartEnablingTwoFactor(_sessionAttempt, Password);

        Assert.False(account.IsTwoFactorEnabled);
    }

    [Fact]
    public void StartEnablingTwoFactor_SecondFactorOn_ThrowsAlreadyEnabled()
    {
        AddTwoFactorAccount();
        Action startEnabling = () => _twoFactorSettingsService.StartEnablingTwoFactor(_sessionAttempt, Password);

        Exception? exception = Record.Exception(startEnabling);

        var rejection = exception as TwoFactorRejectedException;
        Assert.Equal(TwoFactorRejection.AlreadyEnabled, rejection?.Rejection);
    }

    [Fact]
    public void StartEnablingTwoFactor_GuestSession_ThrowsGuestAccountException()
    {
        _sessionVerifier.AddGuest(GuestToken);
        Action startEnabling = () => _twoFactorSettingsService.StartEnablingTwoFactor(_guestAttempt, Password);

        Assert.Throws<GuestAccountException>(startEnabling);
    }

    [Fact]
    public void CompleteEnablingTwoFactor_ValidCode_TurnsTheSecondFactorOn()
    {
        Account account = AddActiveAccount();
        _twoFactorSettingsService.StartEnablingTwoFactor(_sessionAttempt, Password);
        VerificationAnswer answer = CreateAnswer(FakeTwoFactorProvider.ValidCode);

        _twoFactorSettingsService.CompleteEnablingTwoFactor(_sessionAttempt, answer);

        Assert.True(account.IsTwoFactorEnabled);
    }

    [Fact]
    public void CompleteEnablingTwoFactor_ValidCode_RecordsTwoFactorEnabled()
    {
        AddActiveAccount();
        _twoFactorSettingsService.StartEnablingTwoFactor(_sessionAttempt, Password);
        VerificationAnswer answer = CreateAnswer(FakeTwoFactorProvider.ValidCode);

        _twoFactorSettingsService.CompleteEnablingTwoFactor(_sessionAttempt, answer);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[0];
        Assert.Equal(AccessLogResult.TwoFactorEnabled, accessLog.Result);
    }

    [Fact]
    public void CompleteEnablingTwoFactor_WrongCode_KeepsTheSecondFactorOff()
    {
        Account account = AddActiveAccount();
        _twoFactorSettingsService.StartEnablingTwoFactor(_sessionAttempt, Password);
        VerificationAnswer answer = CreateAnswer(WrongCode);
        Action completeEnabling = () => _twoFactorSettingsService.CompleteEnablingTwoFactor(_sessionAttempt, answer);

        _ = Record.Exception(completeEnabling);

        Assert.False(account.IsTwoFactorEnabled);
    }

    [Fact]
    public void CompleteEnablingTwoFactor_GuestSession_ThrowsGuestAccountException()
    {
        _sessionVerifier.AddGuest(GuestToken);
        VerificationAnswer answer = CreateAnswer(FakeTwoFactorProvider.ValidCode);

        Action completeEnabling = () => _twoFactorSettingsService.CompleteEnablingTwoFactor(_guestAttempt, answer);

        Assert.Throws<GuestAccountException>(completeEnabling);
    }

    [Fact]
    public void AbandonEnablingTwoFactor_PendingSetup_DropsTheKey()
    {
        Account account = AddActiveAccount();
        _twoFactorSettingsService.StartEnablingTwoFactor(_sessionAttempt, Password);

        _twoFactorSettingsService.AbandonEnablingTwoFactor(_sessionAttempt, FakeSessionTokenGenerator.Token);

        Assert.Null(account.TwoFactorSecret);
    }

    [Fact]
    public void StartEnablingTwoFactor_TurnedOnElsewhereAfterTheCheck_ThrowsAlreadyEnabled()
    {
        AddActiveAccount();
        _unitOfWork.AccountRepository.ChangeWhileWaiting = TurnOnElsewhereAfterTheCheck;
        Action startEnabling = () => _twoFactorSettingsService.StartEnablingTwoFactor(_sessionAttempt, Password);

        Exception? exception = Record.Exception(startEnabling);

        var rejection = exception as TwoFactorRejectedException;
        Assert.Equal(TwoFactorRejection.AlreadyEnabled, rejection?.Rejection);
    }

    [Fact]
    public void StartEnablingTwoFactor_TurnedOnElsewhereAfterTheCheck_KeepsTheKeyOfThatDevice()
    {
        Account account = AddActiveAccount();
        _unitOfWork.AccountRepository.ChangeWhileWaiting = TurnOnElsewhereAfterTheCheck;
        Action startEnabling = () => _twoFactorSettingsService.StartEnablingTwoFactor(_sessionAttempt, Password);

        _ = Record.Exception(startEnabling);

        Assert.Equal(_keyOfAnotherDevice, account.TwoFactorSecret);
    }

    [Fact]
    public void StartEnablingTwoFactor_PasswordChangedAfterTheCheck_AsksForAnotherCheck()
    {
        AddActiveAccount();
        _unitOfWork.AccountRepository.ChangeWhileWaiting = ReplacePasswordAfterTheCheck;
        Action startEnabling = () => _twoFactorSettingsService.StartEnablingTwoFactor(_sessionAttempt, Password);

        Assert.Throws<ConcurrentChangeException>(startEnabling);
    }

    [Fact]
    public void StartEnablingTwoFactor_RightPassword_SavesTheKeyInATransaction()
    {
        AddActiveAccount();

        _twoFactorSettingsService.StartEnablingTwoFactor(_sessionAttempt, Password);

        Assert.Equal(CheckAndStepLocks, _unitOfWork.CompletedTransactionCount);
    }

    [Fact]
    public void StartDisablingTwoFactor_RightPassword_SavesTheStepInATransaction()
    {
        AddTwoFactorAccount();

        _twoFactorSettingsService.StartDisablingTwoFactor(_sessionAttempt, Password);

        Assert.Equal(CheckAndStepLocks, _unitOfWork.CompletedTransactionCount);
    }

    [Fact]
    public void StartDisablingTwoFactor_TurnedOffElsewhereAfterTheCheck_ThrowsAlreadyDisabled()
    {
        AddTwoFactorAccount();
        _unitOfWork.AccountRepository.ChangeWhileWaiting = TurnOffElsewhereAfterTheCheck;
        Action startDisabling = () => _twoFactorSettingsService.StartDisablingTwoFactor(_sessionAttempt, Password);

        Exception? exception = Record.Exception(startDisabling);

        var rejection = exception as TwoFactorRejectedException;
        Assert.Equal(TwoFactorRejection.AlreadyDisabled, rejection?.Rejection);
    }

    [Fact]
    public void StartDisablingTwoFactor_PasswordChangedAfterTheCheck_AsksForAnotherCheck()
    {
        AddTwoFactorAccount();
        _unitOfWork.AccountRepository.ChangeWhileWaiting = ReplacePasswordAfterTheCheck;
        Action startDisabling = () => _twoFactorSettingsService.StartDisablingTwoFactor(_sessionAttempt, Password);

        Assert.Throws<ConcurrentChangeException>(startDisabling);
    }

    [Fact]
    public void AbandonEnablingTwoFactor_PendingSetup_ClosesTheStep()
    {
        AddActiveAccount();
        _twoFactorSettingsService.StartEnablingTwoFactor(_sessionAttempt, Password);
        VerificationCode setupStep = _unitOfWork.VerificationCodeRepository.VerificationCodes[0];

        _twoFactorSettingsService.AbandonEnablingTwoFactor(_sessionAttempt, FakeSessionTokenGenerator.Token);

        Assert.Equal(VerificationStatus.Invalidated, setupStep.Status);
    }

    [Fact]
    public void AbandonEnablingTwoFactor_PendingSetup_SavesTheChange()
    {
        AddActiveAccount();
        _twoFactorSettingsService.StartEnablingTwoFactor(_sessionAttempt, Password);
        int savesBefore = _unitOfWork.SaveCount;

        _twoFactorSettingsService.AbandonEnablingTwoFactor(_sessionAttempt, FakeSessionTokenGenerator.Token);

        Assert.NotEqual(savesBefore, _unitOfWork.SaveCount);
    }

    [Fact]
    public void AbandonEnablingTwoFactor_EarlierStep_KeepsTheKeyOfTheNewOne()
    {
        Account account = AddActiveAccount();
        _twoFactorSettingsService.StartEnablingTwoFactor(_sessionAttempt, Password);

        _twoFactorSettingsService.AbandonEnablingTwoFactor(_sessionAttempt, UnknownVerificationToken);

        Assert.NotNull(account.TwoFactorSecret);
    }

    [Fact]
    public void AbandonEnablingTwoFactor_StepOfAnotherAccount_LeavesItPending()
    {
        AddActiveAccount();
        AddStepOfAnotherAccount();

        _twoFactorSettingsService.AbandonEnablingTwoFactor(_sessionAttempt, FakeSessionTokenGenerator.Token);

        VerificationCode otherStep = _unitOfWork.VerificationCodeRepository.VerificationCodes[0];
        Assert.Equal(VerificationStatus.Pending, otherStep.Status);
    }

    [Fact]
    public void AbandonEnablingTwoFactor_GuestSession_ThrowsGuestAccountException()
    {
        _sessionVerifier.AddGuest(GuestToken);
        Action abandonEnabling = () => _twoFactorSettingsService.AbandonEnablingTwoFactor(
            _guestAttempt,
            FakeSessionTokenGenerator.Token);

        Assert.Throws<GuestAccountException>(abandonEnabling);
    }

    [Fact]
    public void StartDisablingTwoFactor_RightPassword_ReturnsTheVerificationToken()
    {
        AddTwoFactorAccount();

        PendingVerification pendingVerification = _twoFactorSettingsService.StartDisablingTwoFactor(_sessionAttempt, Password);

        Assert.Equal(FakeSessionTokenGenerator.Token, pendingVerification.VerificationToken);
    }

    [Fact]
    public void StartDisablingTwoFactor_SecondFactorOff_ThrowsAlreadyDisabled()
    {
        AddActiveAccount();
        Action startDisabling = () => _twoFactorSettingsService.StartDisablingTwoFactor(_sessionAttempt, Password);

        Exception? exception = Record.Exception(startDisabling);

        var rejection = exception as TwoFactorRejectedException;
        Assert.Equal(TwoFactorRejection.AlreadyDisabled, rejection?.Rejection);
    }

    [Fact]
    public void StartDisablingTwoFactor_WrongPassword_ThrowsWrongPassword()
    {
        AddTwoFactorAccount();
        Action startDisabling = () => _twoFactorSettingsService.StartDisablingTwoFactor(_sessionAttempt, WrongPassword);

        Exception? exception = Record.Exception(startDisabling);

        var rejection = exception as TwoFactorRejectedException;
        Assert.Equal(TwoFactorRejection.WrongPassword, rejection?.Rejection);
    }

    [Fact]
    public void StartDisablingTwoFactor_WrongPassword_CountsTheFailure()
    {
        Account account = AddTwoFactorAccount();
        Action startDisabling = () => _twoFactorSettingsService.StartDisablingTwoFactor(_sessionAttempt, WrongPassword);

        _ = Record.Exception(startDisabling);

        Assert.Equal(OneFailure, account.FailedLoginCount);
    }

    [Fact]
    public void StartDisablingTwoFactor_ThirdWrongPassword_SaysTooManyAttempts()
    {
        AddTwoFactorAccount();
        Action startDisabling = () => _twoFactorSettingsService.StartDisablingTwoFactor(_sessionAttempt, WrongPassword);
        _ = Record.Exception(startDisabling);
        _ = Record.Exception(startDisabling);

        Exception? exception = Record.Exception(startDisabling);

        var restriction = exception as AccountRestrictedException;
        Assert.Equal(AccountRestriction.TooManyAttempts, restriction?.Restriction);
    }

    [Fact]
    public void StartDisablingTwoFactor_ThirdWrongPassword_ClosesTheSession()
    {
        Account account = AddTwoFactorAccount();
        var session = new Session(account.AccountId, _sessionTokenHash, _now, _connection);
        _unitOfWork.SessionRepository.Add(session);
        Action startDisabling = () => _twoFactorSettingsService.StartDisablingTwoFactor(_sessionAttempt, WrongPassword);
        _ = Record.Exception(startDisabling);
        _ = Record.Exception(startDisabling);

        _ = Record.Exception(startDisabling);

        Assert.Equal(SessionCloseReason.CredentialsChanged, session.CloseReason);
    }

    [Fact]
    public void StartDisablingTwoFactor_LockedAccount_RecordsAccountLocked()
    {
        Account account = AddTwoFactorAccount();
        LockAccount(account);
        Action startDisabling = () => _twoFactorSettingsService.StartDisablingTwoFactor(_sessionAttempt, Password);

        _ = Record.Exception(startDisabling);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[0];
        Assert.Equal(AccessLogResult.AccountLocked, accessLog.Result);
    }

    [Fact]
    public void StartDisablingTwoFactor_UnknownSession_ThrowsInvalidSessionException()
    {
        AddTwoFactorAccount();

        Action startDisabling = () => _twoFactorSettingsService.StartDisablingTwoFactor(_unknownSessionAttempt, Password);

        Assert.Throws<InvalidSessionException>(startDisabling);
    }

    [Fact]
    public void StartDisablingTwoFactor_GuestSession_ThrowsGuestAccountException()
    {
        _sessionVerifier.AddGuest(GuestToken);
        Action startDisabling = () => _twoFactorSettingsService.StartDisablingTwoFactor(_guestAttempt, Password);

        Assert.Throws<GuestAccountException>(startDisabling);
    }

    [Fact]
    public void CompleteDisablingTwoFactor_ValidCode_TurnsTheSecondFactorOff()
    {
        Account account = AddTwoFactorAccount();
        _twoFactorSettingsService.StartDisablingTwoFactor(_sessionAttempt, Password);
        VerificationAnswer answer = CreateAnswer(FakeTwoFactorProvider.ValidCode);

        _twoFactorSettingsService.CompleteDisablingTwoFactor(_sessionAttempt, answer);

        Assert.False(account.IsTwoFactorEnabled);
    }

    [Fact]
    public void CompleteDisablingTwoFactor_ValidCode_RecordsTwoFactorDisabled()
    {
        AddTwoFactorAccount();
        _twoFactorSettingsService.StartDisablingTwoFactor(_sessionAttempt, Password);
        VerificationAnswer answer = CreateAnswer(FakeTwoFactorProvider.ValidCode);

        _twoFactorSettingsService.CompleteDisablingTwoFactor(_sessionAttempt, answer);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[0];
        Assert.Equal(AccessLogResult.TwoFactorDisabled, accessLog.Result);
    }

    [Fact]
    public void CompleteDisablingTwoFactor_WrongCode_KeepsTheSecondFactorOn()
    {
        Account account = AddTwoFactorAccount();
        _twoFactorSettingsService.StartDisablingTwoFactor(_sessionAttempt, Password);
        VerificationAnswer answer = CreateAnswer(WrongCode);
        Action completeDisabling = () => _twoFactorSettingsService.CompleteDisablingTwoFactor(_sessionAttempt, answer);

        _ = Record.Exception(completeDisabling);

        Assert.True(account.IsTwoFactorEnabled);
    }

    [Fact]
    public void CompleteDisablingTwoFactor_NinthWrongCode_ClosesTheSession()
    {
        Account account = AddTwoFactorAccount();
        Session session = AddSession(account);
        VerificationAnswer answer = CreateAnswer(WrongCode);
        Action startDisabling = () => _twoFactorSettingsService.StartDisablingTwoFactor(_sessionAttempt, Password);
        Action completeDisabling = () => _twoFactorSettingsService.CompleteDisablingTwoFactor(_sessionAttempt, answer);

        FailCodesUntilTheLock(startDisabling, completeDisabling);

        Assert.Equal(SessionCloseReason.CredentialsChanged, session.CloseReason);
    }

    [Fact]
    public void CompleteEnablingTwoFactor_ThirdWrongCodeAfterTwoFailedLogins_ClosesTheSession()
    {
        Account account = AddActiveAccount();
        Session session = AddSession(account);
        _twoFactorSettingsService.StartEnablingTwoFactor(_sessionAttempt, Password);
        account.RecordFailedLogin(_now);
        account.RecordFailedLogin(_now);
        VerificationAnswer answer = CreateAnswer(WrongCode);
        Action completeEnabling = () => _twoFactorSettingsService.CompleteEnablingTwoFactor(_sessionAttempt, answer);
        _ = Record.Exception(completeEnabling);
        _ = Record.Exception(completeEnabling);

        _ = Record.Exception(completeEnabling);

        Assert.Equal(SessionCloseReason.CredentialsChanged, session.CloseReason);
    }

    [Fact]
    public void CompleteDisablingWithEmailCode_NinthWrongCode_ClosesTheSession()
    {
        Account account = AddTwoFactorAccount();
        Session session = AddSession(account);
        VerificationAnswer answer = CreateAnswer(WrongCode);
        Action startDisabling = () => _twoFactorSettingsService.StartDisablingTwoFactor(_sessionAttempt, Password);
        Action completeDisabling = () => _twoFactorSettingsService.CompleteDisablingWithEmailCode(
            _sessionAttempt,
            answer);

        FailCodesUntilTheLock(startDisabling, completeDisabling);

        Assert.Equal(SessionCloseReason.CredentialsChanged, session.CloseReason);
    }

    [Fact]
    public void CompleteDisablingTwoFactor_WithoutStarting_ThrowsInvalidVerificationException()
    {
        AddTwoFactorAccount();
        VerificationAnswer answer = CreateAnswer(FakeTwoFactorProvider.ValidCode);

        Action completeDisabling = () => _twoFactorSettingsService.CompleteDisablingTwoFactor(_sessionAttempt, answer);

        Assert.Throws<InvalidVerificationException>(completeDisabling);
    }

    [Fact]
    public void CompleteDisablingTwoFactor_GuestSession_ThrowsGuestAccountException()
    {
        _sessionVerifier.AddGuest(GuestToken);
        VerificationAnswer answer = CreateAnswer(FakeTwoFactorProvider.ValidCode);

        Action completeDisabling = () => _twoFactorSettingsService.CompleteDisablingTwoFactor(_guestAttempt, answer);

        Assert.Throws<GuestAccountException>(completeDisabling);
    }

    [Fact]
    public void SendRemovalEmailCode_OwnStep_RecordsRemovalEmailCodeSent()
    {
        AddTwoFactorAccount();
        _twoFactorSettingsService.StartDisablingTwoFactor(_sessionAttempt, Password);

        _twoFactorSettingsService.SendRemovalEmailCode(_sessionAttempt, FakeSessionTokenGenerator.Token);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[0];
        Assert.Equal(AccessLogResult.RemovalEmailCodeSent, accessLog.Result);
    }

    [Fact]
    public void SendRemovalEmailCode_StepOfAnotherAccount_ThrowsInvalidVerificationException()
    {
        AddTwoFactorAccount();
        AddStepOfAnotherAccount();

        Action sendRemovalEmailCode = () => _twoFactorSettingsService.SendRemovalEmailCode(
            _sessionAttempt,
            FakeSessionTokenGenerator.Token);

        Assert.Throws<InvalidVerificationException>(sendRemovalEmailCode);
    }

    [Fact]
    public void SendRemovalEmailCode_GuestSession_ThrowsGuestAccountException()
    {
        _sessionVerifier.AddGuest(GuestToken);
        Action sendRemovalEmailCode = () => _twoFactorSettingsService.SendRemovalEmailCode(
            _guestAttempt,
            FakeSessionTokenGenerator.Token);

        Assert.Throws<GuestAccountException>(sendRemovalEmailCode);
    }

    [Fact]
    public void CompleteDisablingWithEmailCode_RightCode_TurnsTheSecondFactorOff()
    {
        Account account = AddTwoFactorAccount();
        _twoFactorSettingsService.StartDisablingTwoFactor(_sessionAttempt, Password);
        _twoFactorSettingsService.SendRemovalEmailCode(_sessionAttempt, FakeSessionTokenGenerator.Token);
        VerificationAnswer answer = CreateAnswer(EmailCode);

        _twoFactorSettingsService.CompleteDisablingWithEmailCode(_sessionAttempt, answer);

        Assert.False(account.IsTwoFactorEnabled);
    }

    [Fact]
    public void CompleteDisablingWithEmailCode_RightCode_RecordsTwoFactorDisabledByEmail()
    {
        AddTwoFactorAccount();
        _twoFactorSettingsService.StartDisablingTwoFactor(_sessionAttempt, Password);
        _twoFactorSettingsService.SendRemovalEmailCode(_sessionAttempt, FakeSessionTokenGenerator.Token);
        VerificationAnswer answer = CreateAnswer(EmailCode);

        _twoFactorSettingsService.CompleteDisablingWithEmailCode(_sessionAttempt, answer);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[^1];
        Assert.Equal(AccessLogResult.TwoFactorDisabledByEmail, accessLog.Result);
    }

    [Fact]
    public void CompleteDisablingWithEmailCode_WrongCode_KeepsTheSecondFactorOn()
    {
        Account account = AddTwoFactorAccount();
        _twoFactorSettingsService.StartDisablingTwoFactor(_sessionAttempt, Password);
        _twoFactorSettingsService.SendRemovalEmailCode(_sessionAttempt, FakeSessionTokenGenerator.Token);
        VerificationAnswer answer = CreateAnswer(WrongCode);
        Action completeDisabling = () => _twoFactorSettingsService.CompleteDisablingWithEmailCode(
            _sessionAttempt,
            answer);

        _ = Record.Exception(completeDisabling);

        Assert.True(account.IsTwoFactorEnabled);
    }

    [Fact]
    public void CompleteDisablingWithEmailCode_WrongCode_RecordsRemovalEmailCodeRejected()
    {
        AddTwoFactorAccount();
        _twoFactorSettingsService.StartDisablingTwoFactor(_sessionAttempt, Password);
        _twoFactorSettingsService.SendRemovalEmailCode(_sessionAttempt, FakeSessionTokenGenerator.Token);
        VerificationAnswer answer = CreateAnswer(WrongCode);
        Action completeDisabling = () => _twoFactorSettingsService.CompleteDisablingWithEmailCode(
            _sessionAttempt,
            answer);

        _ = Record.Exception(completeDisabling);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[^1];
        Assert.Equal(AccessLogResult.RemovalEmailCodeRejected, accessLog.Result);
    }

    [Fact]
    public void CompleteDisablingWithEmailCode_StepOfAnotherAccount_ThrowsInvalidVerificationException()
    {
        AddTwoFactorAccount();
        AddStepOfAnotherAccount();
        VerificationAnswer answer = CreateAnswer(EmailCode);

        Action completeDisabling = () => _twoFactorSettingsService.CompleteDisablingWithEmailCode(
            _sessionAttempt,
            answer);

        Assert.Throws<InvalidVerificationException>(completeDisabling);
    }

    [Fact]
    public void CompleteDisablingTwoFactor_ValidCode_SendsTheRemovalNotice()
    {
        AddTwoFactorAccount();
        _twoFactorSettingsService.StartDisablingTwoFactor(_sessionAttempt, Password);
        VerificationAnswer answer = CreateAnswer(FakeTwoFactorProvider.ValidCode);

        _twoFactorSettingsService.CompleteDisablingTwoFactor(_sessionAttempt, answer);

        _emailSender.Received(1).Send(Arg.Is<VerificationEmail>(email => IsRemovalNotice(email)));
    }

    [Fact]
    public void CompleteDisablingTwoFactor_ValidCode_SendsTheNoticeToTheAccountEmail()
    {
        AddTwoFactorAccount();
        _twoFactorSettingsService.StartDisablingTwoFactor(_sessionAttempt, Password);
        VerificationAnswer answer = CreateAnswer(FakeTwoFactorProvider.ValidCode);

        _twoFactorSettingsService.CompleteDisablingTwoFactor(_sessionAttempt, answer);

        _emailSender.Received(1).Send(Arg.Is<VerificationEmail>(email => email.Recipient == Email));
    }

    [Fact]
    public void CompleteDisablingTwoFactor_WrongCode_SendsNoNotice()
    {
        AddTwoFactorAccount();
        _twoFactorSettingsService.StartDisablingTwoFactor(_sessionAttempt, Password);
        VerificationAnswer answer = CreateAnswer(WrongCode);
        Action completeDisabling = () => _twoFactorSettingsService.CompleteDisablingTwoFactor(_sessionAttempt, answer);

        _ = Record.Exception(completeDisabling);

        _emailSender.DidNotReceiveWithAnyArgs().Send(default!);
    }

    [Fact]
    public void CompleteDisablingTwoFactor_NoticeNotDelivered_KeepsTheSecondFactorOff()
    {
        Account account = AddTwoFactorAccount();
        _twoFactorSettingsService.StartDisablingTwoFactor(_sessionAttempt, Password);
        FailRemovalNotice();
        VerificationAnswer answer = CreateAnswer(FakeTwoFactorProvider.ValidCode);

        _twoFactorSettingsService.CompleteDisablingTwoFactor(_sessionAttempt, answer);

        Assert.False(account.IsTwoFactorEnabled);
    }

    [Fact]
    public void CompleteDisablingTwoFactor_NoticeNotDelivered_KeepsTheAccessLog()
    {
        AddTwoFactorAccount();
        _twoFactorSettingsService.StartDisablingTwoFactor(_sessionAttempt, Password);
        FailRemovalNotice();
        VerificationAnswer answer = CreateAnswer(FakeTwoFactorProvider.ValidCode);

        _twoFactorSettingsService.CompleteDisablingTwoFactor(_sessionAttempt, answer);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[^1];
        Assert.Equal(AccessLogResult.TwoFactorDisabled, accessLog.Result);
    }

    [Fact]
    public void CompleteDisablingWithEmailCode_RightCode_SendsTheRemovalNotice()
    {
        AddTwoFactorAccount();
        _twoFactorSettingsService.StartDisablingTwoFactor(_sessionAttempt, Password);
        _twoFactorSettingsService.SendRemovalEmailCode(_sessionAttempt, FakeSessionTokenGenerator.Token);
        VerificationAnswer answer = CreateAnswer(EmailCode);

        _twoFactorSettingsService.CompleteDisablingWithEmailCode(_sessionAttempt, answer);

        _emailSender.Received(1).Send(Arg.Is<VerificationEmail>(email => IsRemovalNotice(email)));
    }

    [Fact]
    public void CompleteDisablingWithEmailCode_NoticeNotDelivered_KeepsTheSecondFactorOff()
    {
        Account account = AddTwoFactorAccount();
        _twoFactorSettingsService.StartDisablingTwoFactor(_sessionAttempt, Password);
        _twoFactorSettingsService.SendRemovalEmailCode(_sessionAttempt, FakeSessionTokenGenerator.Token);
        FailRemovalNotice();
        VerificationAnswer answer = CreateAnswer(EmailCode);

        _twoFactorSettingsService.CompleteDisablingWithEmailCode(_sessionAttempt, answer);

        Assert.False(account.IsTwoFactorEnabled);
    }

    [Fact]
    public void CompleteDisablingWithEmailCode_NoticeNotDelivered_KeepsTheAccessLog()
    {
        AddTwoFactorAccount();
        _twoFactorSettingsService.StartDisablingTwoFactor(_sessionAttempt, Password);
        _twoFactorSettingsService.SendRemovalEmailCode(_sessionAttempt, FakeSessionTokenGenerator.Token);
        FailRemovalNotice();
        VerificationAnswer answer = CreateAnswer(EmailCode);

        _twoFactorSettingsService.CompleteDisablingWithEmailCode(_sessionAttempt, answer);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[^1];
        Assert.Equal(AccessLogResult.TwoFactorDisabledByEmail, accessLog.Result);
    }

    [Fact]
    public void CompleteDisablingTwoFactor_ValidCode_SendsTheNoticeAfterSaving()
    {
        AddTwoFactorAccount();
        _twoFactorSettingsService.StartDisablingTwoFactor(_sessionAttempt, Password);
        VerificationAnswer answer = CreateAnswer(FakeTwoFactorProvider.ValidCode);
        _emailSender.When(SendRemovalNotice).Do(RecordSavesBeforeNotice);
        int savesBeforeCompleting = _unitOfWork.SaveCount;

        _twoFactorSettingsService.CompleteDisablingTwoFactor(_sessionAttempt, answer);

        Assert.True(_savesBeforeNotice > savesBeforeCompleting);
    }

    [Fact]
    public void CompleteEnablingTwoFactor_ValidCode_SendsTheEnabledNotice()
    {
        AddActiveAccount();
        _twoFactorSettingsService.StartEnablingTwoFactor(_sessionAttempt, Password);
        VerificationAnswer answer = CreateAnswer(FakeTwoFactorProvider.ValidCode);

        _twoFactorSettingsService.CompleteEnablingTwoFactor(_sessionAttempt, answer);

        _emailSender.Received(1).Send(Arg.Is<VerificationEmail>(
            email => email.Kind == VerificationEmailKind.TwoFactorEnabledNotice && email.Recipient == Email));
    }

    [Fact]
    public void CompleteEnablingTwoFactor_WrongCode_SendsNoNotice()
    {
        AddActiveAccount();
        _twoFactorSettingsService.StartEnablingTwoFactor(_sessionAttempt, Password);
        VerificationAnswer answer = CreateAnswer(WrongCode);
        Action completeEnabling = () => _twoFactorSettingsService.CompleteEnablingTwoFactor(_sessionAttempt, answer);

        _ = Record.Exception(completeEnabling);

        _emailSender.DidNotReceiveWithAnyArgs().Send(default!);
    }

    [Fact]
    public void CompleteEnablingTwoFactor_ValidCode_SendsTheNoticeAfterSaving()
    {
        AddActiveAccount();
        _twoFactorSettingsService.StartEnablingTwoFactor(_sessionAttempt, Password);
        _emailSender.WhenForAnyArgs(sender => sender.Send(default!)).Do(RecordSavesBeforeNotice);
        VerificationAnswer answer = CreateAnswer(FakeTwoFactorProvider.ValidCode);

        _twoFactorSettingsService.CompleteEnablingTwoFactor(_sessionAttempt, answer);

        Assert.Equal(_unitOfWork.SaveCount, _savesBeforeNotice);
    }

    [Fact]
    public void CompleteEnablingTwoFactor_NoticeNotDelivered_KeepsTheSecondFactorOn()
    {
        Account account = AddActiveAccount();
        _twoFactorSettingsService.StartEnablingTwoFactor(_sessionAttempt, Password);
        _emailSender.WhenForAnyArgs(sender => sender.Send(default!)).Throw(new VerificationEmailException());
        VerificationAnswer answer = CreateAnswer(FakeTwoFactorProvider.ValidCode);

        _twoFactorSettingsService.CompleteEnablingTwoFactor(_sessionAttempt, answer);

        Assert.True(account.IsTwoFactorEnabled);
    }

    [Fact]
    public void AbandonDisablingTwoFactor_WithAnEmailCode_InvalidatesTheEmailCode()
    {
        AddTwoFactorAccount();
        _twoFactorSettingsService.StartDisablingTwoFactor(_sessionAttempt, Password);
        _twoFactorSettingsService.SendRemovalEmailCode(_sessionAttempt, FakeSessionTokenGenerator.Token);

        _twoFactorSettingsService.AbandonDisablingTwoFactor(_sessionAttempt, FakeSessionTokenGenerator.Token);

        VerificationCode emailCode = _unitOfWork.VerificationCodeRepository.VerificationCodes.Last();
        Assert.Equal(VerificationStatus.Invalidated, emailCode.Status);
    }

    [Fact]
    public void AbandonDisablingTwoFactor_PendingVerification_InvalidatesIt()
    {
        AddTwoFactorAccount();
        _twoFactorSettingsService.StartDisablingTwoFactor(_sessionAttempt, Password);

        _twoFactorSettingsService.AbandonDisablingTwoFactor(_sessionAttempt, FakeSessionTokenGenerator.Token);

        VerificationCode verification = _unitOfWork.VerificationCodeRepository.VerificationCodes[0];
        Assert.Equal(VerificationStatus.Invalidated, verification.Status);
    }

    [Fact]
    public void AbandonDisablingTwoFactor_PendingStep_SavesTheChange()
    {
        AddTwoFactorAccount();
        _twoFactorSettingsService.StartDisablingTwoFactor(_sessionAttempt, Password);
        int savesBefore = _unitOfWork.SaveCount;

        _twoFactorSettingsService.AbandonDisablingTwoFactor(_sessionAttempt, FakeSessionTokenGenerator.Token);

        Assert.NotEqual(savesBefore, _unitOfWork.SaveCount);
    }

    [Fact]
    public void AbandonDisablingTwoFactor_StepOfAnotherAccount_LeavesItPending()
    {
        AddTwoFactorAccount();
        AddStepOfAnotherAccount();

        _twoFactorSettingsService.AbandonDisablingTwoFactor(_sessionAttempt, FakeSessionTokenGenerator.Token);

        VerificationCode otherStep = _unitOfWork.VerificationCodeRepository.VerificationCodes[0];
        Assert.Equal(VerificationStatus.Pending, otherStep.Status);
    }

    [Fact]
    public void AbandonDisablingTwoFactor_GuestSession_ThrowsGuestAccountException()
    {
        _sessionVerifier.AddGuest(GuestToken);
        Action abandonDisabling = () => _twoFactorSettingsService.AbandonDisablingTwoFactor(
            _guestAttempt,
            FakeSessionTokenGenerator.Token);

        Assert.Throws<GuestAccountException>(abandonDisabling);
    }

    private Account AddTwoFactorAccount()
    {
        Account account = AddActiveAccount();
        account.StartTwoFactorSetup(FakeTwoFactorProvider.StoredSecret);
        account.RecordTwoFactorStep(EarlierTimeStep);
        account.EnableTwoFactor();
        return account;
    }

    private Account AddActiveAccount()
    {
        Account account = AccountSampleFactory.CreatePending(Nickname, Email);
        byte[] passwordHash = FakePasswordHasher.ComputeHash(Password);
        account.ChangePassword(passwordHash, _salt);
        account.Activate();
        _unitOfWork.AccountRepository.AddAccount(account);
        var player = new ConnectedPlayer(account.AccountId, Nickname);
        _sessionVerifier.Add(SessionToken, player);
        return account;
    }

    private void TurnOnElsewhereAfterTheCheck(Account account)
    {
        _lockCount++;
        if (_lockCount == CheckAndStepLocks)
        {
            account.StartTwoFactorSetup(_keyOfAnotherDevice);
            account.EnableTwoFactor();
        }
    }

    private void TurnOffElsewhereAfterTheCheck(Account account)
    {
        _lockCount++;
        if (_lockCount == CheckAndStepLocks)
        {
            account.DisableTwoFactor();
        }
    }

    private void ReplacePasswordAfterTheCheck(Account account)
    {
        _lockCount++;
        if (_lockCount == CheckAndStepLocks)
        {
            byte[] passwordHash = FakePasswordHasher.ComputeHash(OtherPassword);
            account.ChangePassword(passwordHash, _salt);
        }
    }

    private void AddStepOfAnotherAccount()
    {
        var stepOfAnotherAccount = new VerificationCode(
            OtherAccountId,
            VerificationPurpose.TwoFactor,
            _verificationTokenHash,
            _now,
            _now.AddMinutes(VerificationMinutes));
        _unitOfWork.VerificationCodeRepository.Add(stepOfAnotherAccount);
    }

    private static bool IsRemovalNotice(VerificationEmail email)
    {
        return email.Kind == VerificationEmailKind.TwoFactorRemovedNotice && email.Code.Length == 0;
    }

    private void FailRemovalNotice()
    {
        _emailSender.When(SendRemovalNotice).Throw(new VerificationEmailException());
    }

    private static void SendRemovalNotice(IVerificationEmailSender sender)
    {
        sender.Send(Arg.Is<VerificationEmail>(email => IsRemovalNotice(email)));
    }

    private void RecordSavesBeforeNotice(CallInfo call)
    {
        _savesBeforeNotice = _unitOfWork.SaveCount;
    }

    private static VerificationAnswer CreateAnswer(string code)
    {
        return new VerificationAnswer(FakeSessionTokenGenerator.Token, code);
    }

    private Session AddSession(Account account)
    {
        var session = new Session(account.AccountId, _sessionTokenHash, _now, _connection);
        _unitOfWork.SessionRepository.Add(session);
        return session;
    }

    private static void FailCodesUntilTheLock(Action startStep, Action enterWrongCode)
    {
        for (int codeIndex = 0; codeIndex < WrongCodesThatLock; codeIndex++)
        {
            if (codeIndex % WrongCodesInAStep == 0)
            {
                startStep();
            }

            _ = Record.Exception(enterWrongCode);
        }
    }

    private static void LockAccount(Account account)
    {
        for (int failureIndex = 0; failureIndex < FailuresThatLock; failureIndex++)
        {
            account.RecordFailedLogin(_now);
        }
    }
}
