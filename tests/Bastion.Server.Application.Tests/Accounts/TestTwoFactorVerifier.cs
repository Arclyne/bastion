using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Accounts;
using Bastion.Domain.Auditing;
using Bastion.Domain.Common;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Accounts.TwoFactor;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Mail;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Application.Tests.Fakes;
using NSubstitute;
using NSubstitute.Core;
using Xunit;

namespace Bastion.Server.Application.Tests.Accounts;

public sealed class TestTwoFactorVerifier
{
    private const string Nickname = "marta_muros";
    private const string Email = "marta@example.com";
    private const string WrongCode = "000000";
    private const string EmailCode = FakeVerificationCodeGenerator.Code;
    private const long EarlierTimeStep = FakeTwoFactorProvider.ValidCodeTimeStep - 10;
    private const int OneSave = 1;
    private const int OneDiscard = 1;
    private const int OneTransaction = 1;
    private const int VerificationMinutes = 5;
    private const int MinutesAfterExpiry = 6;
    private const int TwoAttemptsLeft = 2;
    private const int FailuresThatLock = 3;
    private const int FailuresBeforeLock = 2;
    private const byte OneFailure = 1;
    private const byte NoWrongCodes = 0;
    private const int OneSecondLeft = 1;
    private const int SecondsBeforeTheMinuteEnds = 59;
    private const int SecondsInTheMinute = 60;
    private const int NoWaitSeconds = 0;
    private const int NoPendingCodes = 0;
    private const int NoOpenSessions = 0;
    private const int MinutesBetweenSteps = 2;
    private const EmailCodeUse UnknownUse = (EmailCodeUse)99;

    private static readonly DateTime _now = new(2026, 11, 27, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _expectedExpiry = _now.AddMinutes(VerificationMinutes);
    private static readonly DateTime _afterExpiry = _now.AddMinutes(MinutesAfterExpiry);
    private static readonly DateTime _lastSecondOfTheMinute = _now.AddSeconds(SecondsBeforeTheMinuteEnds);
    private static readonly DateTime _minuteLater = _now.AddSeconds(SecondsInTheMinute);
    private static readonly DateTime _secondStepStart = _now.AddMinutes(MinutesBetweenSteps);
    private static readonly byte[] _sessionTokenHash = [4, 5, 6];
    private static readonly ClientConnection _connection = new("10.0.0.7", "device-1", "0.1.0");

    private static readonly AccessLogResult[] _exhaustedByEmailResults =
    [
        AccessLogResult.LoginEmailCodeSent,
        AccessLogResult.LoginEmailCodeRejected,
        AccessLogResult.LoginEmailCodeRejected,
        AccessLogResult.LoginEmailCodeRejected,
        AccessLogResult.TwoFactorFailed,
    ];

    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly IVerificationEmailSender _emailSender = Substitute.For<IVerificationEmailSender>();
    private readonly ISessionChannelCloser _sessionChannelCloser = Substitute.For<ISessionChannelCloser>();
    private readonly TwoFactorVerifier _verifier;
    private readonly List<int> _pendingCountsWhenSaving = [];
    private readonly List<int> _openSessionCountsWhenSaving = [];
    private int _saveCountWhenClosing;
    private VerificationStatus _codeStatusWhenLocking = VerificationStatus.Used;

    public TestTwoFactorVerifier()
    {
        var tokenGenerator = new FakeSessionTokenGenerator();
        var twoFactorProvider = new FakeTwoFactorProvider();
        var codeGenerator = new FakeVerificationCodeGenerator();
        _verifier = new TwoFactorVerifier(
            _unitOfWork,
            tokenGenerator,
            twoFactorProvider,
            codeGenerator,
            _emailSender,
            new ConcurrentChangeRetry(_unitOfWork),
            _sessionChannelCloser);
    }

    [Fact]
    public void Start_TwoFactorAccount_ReturnsTheVerificationToken()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);

        PendingVerification pendingVerification = _verifier.Start(account, _now);

        Assert.Equal(FakeSessionTokenGenerator.Token, pendingVerification.VerificationToken);
    }

    [Fact]
    public void Start_TwoFactorAccount_ExpiresInFiveMinutes()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);

        PendingVerification pendingVerification = _verifier.Start(account, _now);

        Assert.Equal(_expectedExpiry, pendingVerification.ExpiresAt);
    }

    [Fact]
    public void Start_SecondTime_InvalidatesTheFirst()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);

        _verifier.Start(account, _now);

        VerificationCode firstVerification = _unitOfWork.VerificationCodeRepository.VerificationCodes[0];
        Assert.Equal(VerificationStatus.Invalidated, firstVerification.Status);
    }

    [Fact]
    public void Start_PendingEmailCode_InvalidatesIt()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        SendEmailCode(EmailCodeUse.LogIn, _now);

        _verifier.Start(account, _now);

        Assert.Equal(VerificationStatus.Invalidated, FindEmailCode().Status);
    }

    [Fact]
    public void Verify_ValidCode_ReturnsTheAccount()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        EnteredAuthenticatorCode enteredCode = CreateAuthenticatorCode(
            FakeTwoFactorProvider.ValidCode,
            AuthenticatorCodeUse.LogIn);

        Account verifiedAccount = _verifier.Verify(enteredCode, _connection, _now);

        Assert.Same(account, verifiedAccount);
    }

    [Fact]
    public void Verify_ValidCode_MarksTheVerificationUsed()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        EnteredAuthenticatorCode enteredCode = CreateAuthenticatorCode(
            FakeTwoFactorProvider.ValidCode,
            AuthenticatorCodeUse.LogIn);

        _verifier.Verify(enteredCode, _connection, _now);

        VerificationCode verification = _unitOfWork.VerificationCodeRepository.VerificationCodes[0];
        Assert.Equal(VerificationStatus.Used, verification.Status);
    }

    [Fact]
    public void Verify_ValidCodeWithAPendingEmailCode_InvalidatesTheEmailCode()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        SendEmailCode(EmailCodeUse.LogIn, _now);
        EnteredAuthenticatorCode enteredCode = CreateAuthenticatorCode(
            FakeTwoFactorProvider.ValidCode,
            AuthenticatorCodeUse.LogIn);

        _verifier.Verify(enteredCode, _connection, _now);

        Assert.Equal(VerificationStatus.Invalidated, FindEmailCode().Status);
    }

    [Fact]
    public void Verify_WrongCode_LeavesTwoAttempts()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        Action verify = CreateVerify(_now, WrongCode);

        Exception? exception = Record.Exception(verify);

        var rejection = exception as TwoFactorCodeRejectedException;
        Assert.Equal(TwoAttemptsLeft, rejection?.RemainingAttempts);
    }

    [Fact]
    public void Verify_ThirdWrongCode_ThrowsAttemptsExhausted()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        Action verify = CreateVerify(_now, WrongCode);
        _ = Record.Exception(verify);
        _ = Record.Exception(verify);

        Exception? exception = Record.Exception(verify);

        var rejection = exception as TwoFactorCodeRejectedException;
        Assert.Equal(TwoFactorCodeRejection.AttemptsExhausted, rejection?.Rejection);
    }

    [Fact]
    public void Verify_ThirdWrongCode_RecordsTwoFactorFailed()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        Action verify = CreateVerify(_now, WrongCode);
        _ = Record.Exception(verify);
        _ = Record.Exception(verify);

        _ = Record.Exception(verify);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[0];
        Assert.Equal(AccessLogResult.TwoFactorFailed, accessLog.Result);
    }

    [Fact]
    public void Verify_ThirdWrongCode_CountsTheFailure()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        Action verify = CreateVerify(_now, WrongCode);
        _ = Record.Exception(verify);
        _ = Record.Exception(verify);

        _ = Record.Exception(verify);

        Assert.Equal(OneFailure, account.FailedLoginCount);
    }

    [Fact]
    public void Verify_ThirdWrongCodeAcrossTwoSteps_CountsTheFailure()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        FailTwoCodesInANewStep(account);
        _verifier.Start(account, _now);
        Action verify = CreateVerify(_now, WrongCode);

        _ = Record.Exception(verify);

        Assert.Equal(OneFailure, account.FailedLoginCount);
    }

    [Fact]
    public void Verify_ThirdWrongCodeAcrossTwoSteps_RecordsTwoFactorFailed()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        FailTwoCodesInANewStep(account);
        _verifier.Start(account, _now);
        Action verify = CreateVerify(_now, WrongCode);

        _ = Record.Exception(verify);

        IEnumerable<AccessLogResult> recordedResults =
            _unitOfWork.AccessLogRepository.AccessLogs.Select(accessLog => accessLog.Result);
        Assert.Equal([AccessLogResult.TwoFactorFailed], recordedResults);
    }

    [Fact]
    public void Verify_WrongCodeThatLocksMidStep_ThrowsAccountLocked()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        RecordFailedLogins(account, FailuresBeforeLock);
        FailTwoCodesInANewStep(account);
        _verifier.Start(account, _now);
        Action verify = CreateVerify(_now, WrongCode);

        Exception? exception = Record.Exception(verify);

        var restriction = exception as AccountRestrictedException;
        Assert.Equal(AccountRestriction.Locked, restriction?.Restriction);
    }

    [Fact]
    public void Verify_WrongCodeThatLocksMidStep_EndsTheStep()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        RecordFailedLogins(account, FailuresBeforeLock);
        FailTwoCodesInANewStep(account);
        _verifier.Start(account, _now);
        Action verify = CreateVerify(_now, WrongCode);

        _ = Record.Exception(verify);

        Lookup<VerificationCode> pendingStep = _verifier.FindPending(FakeSessionTokenGenerator.Token);
        Assert.False(pendingStep.IsFound);
    }

    [Fact]
    public void Verify_ThirdWrongCodeWithAPendingEmailCode_InvalidatesTheEmailCode()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        SendEmailCode(EmailCodeUse.LogIn, _now);
        Action verify = CreateVerify(_now, WrongCode);
        _ = Record.Exception(verify);
        _ = Record.Exception(verify);

        _ = Record.Exception(verify);

        Assert.Equal(VerificationStatus.Invalidated, FindEmailCode().Status);
    }

    [Fact]
    public void Verify_CodeOfAUsedTimeStep_ThrowsCodeAlreadyUsed()
    {
        Account account = AddTwoFactorAccount(FakeTwoFactorProvider.ValidCodeTimeStep);
        _verifier.Start(account, _now);
        Action verify = CreateVerify(_now, FakeTwoFactorProvider.ValidCode);

        Exception? exception = Record.Exception(verify);

        var rejection = exception as TwoFactorCodeRejectedException;
        Assert.Equal(TwoFactorCodeRejection.CodeAlreadyUsed, rejection?.Rejection);
    }

    [Fact]
    public void Verify_CodeOfAUsedTimeStep_LeavesTwoAttempts()
    {
        Account account = AddTwoFactorAccount(FakeTwoFactorProvider.ValidCodeTimeStep);
        _verifier.Start(account, _now);
        Action verify = CreateVerify(_now, FakeTwoFactorProvider.ValidCode);

        Exception? exception = Record.Exception(verify);

        var rejection = exception as TwoFactorCodeRejectedException;
        Assert.Equal(TwoAttemptsLeft, rejection?.RemainingAttempts);
    }

    [Fact]
    public void Verify_ThirdWrongCodeAfterTwoFailures_ThrowsAccountLocked()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        RecordFailedLogins(account, FailuresBeforeLock);
        _verifier.Start(account, _now);
        Action verify = CreateVerify(_now, WrongCode);
        _ = Record.Exception(verify);
        _ = Record.Exception(verify);

        Exception? exception = Record.Exception(verify);

        var restriction = exception as AccountRestrictedException;
        Assert.Equal(AccountRestriction.Locked, restriction?.Restriction);
    }

    [Fact]
    public void Verify_CodeFromSettingsThatLocks_SaysTooManyAttempts()
    {
        PrepareTheCodeThatLocks(EarlierTimeStep);
        Action verify = CreateVerifyFor(AuthenticatorCodeUse.AccountSettings, WrongCode);

        Exception? exception = Record.Exception(verify);

        var restriction = exception as AccountRestrictedException;
        Assert.Equal(AccountRestriction.TooManyAttempts, restriction?.Restriction);
    }

    [Fact]
    public void Verify_CodeFromSettingsThatLocks_ClosesTheSession()
    {
        Account account = PrepareTheCodeThatLocks(EarlierTimeStep);
        Session session = AddSession(account);
        Action verify = CreateVerifyFor(AuthenticatorCodeUse.AccountSettings, WrongCode);

        _ = Record.Exception(verify);

        Assert.Equal(SessionCloseReason.CredentialsChanged, session.CloseReason);
    }

    [Fact]
    public void Verify_UsedCodeFromSettingsThatLocks_ClosesTheSession()
    {
        Account account = PrepareTheCodeThatLocks(FakeTwoFactorProvider.ValidCodeTimeStep);
        Session session = AddSession(account);
        Action verify = CreateVerifyFor(AuthenticatorCodeUse.AccountSettings, FakeTwoFactorProvider.ValidCode);

        _ = Record.Exception(verify);

        Assert.Equal(SessionCloseReason.CredentialsChanged, session.CloseReason);
    }

    [Fact]
    public void Verify_CodeFromSettingsThatLocks_SavesTheLockWithTheClosedSession()
    {
        Account account = PrepareTheCodeThatLocks(EarlierTimeStep);
        AddSession(account);
        _unitOfWork.WhenSaving = CountOpenSessions;
        Action verify = CreateVerifyFor(AuthenticatorCodeUse.AccountSettings, WrongCode);

        _ = Record.Exception(verify);

        Assert.Equal([NoOpenSessions], _openSessionCountsWhenSaving);
    }

    [Fact]
    public void Verify_CodeFromSettingsThatLocks_ClosesTheChannelsOfTheAccount()
    {
        Account account = PrepareTheCodeThatLocks(EarlierTimeStep);
        Action verify = CreateVerifyFor(AuthenticatorCodeUse.AccountSettings, WrongCode);

        _ = Record.Exception(verify);

        _sessionChannelCloser.Received(1).CloseAccountChannels(account.AccountId);
    }

    [Fact]
    public void Verify_CodeFromSettingsThatLocks_ClosesTheChannelsAfterSaving()
    {
        Account account = PrepareTheCodeThatLocks(EarlierTimeStep);
        int savesBefore = _unitOfWork.SaveCount;
        _sessionChannelCloser
            .When(channelCloser => channelCloser.CloseAccountChannels(account.AccountId))
            .Do(RecordSavesWhenClosing);
        Action verify = CreateVerifyFor(AuthenticatorCodeUse.AccountSettings, WrongCode);

        _ = Record.Exception(verify);

        Assert.Equal(savesBefore + OneSave, _saveCountWhenClosing);
    }

    [Fact]
    public void Verify_CodeFromSettingsThatDoesNotLock_KeepsTheSessionOpen()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        FailTwoCodesInANewStep(account);
        Session session = AddSession(account);
        Action verify = CreateVerifyFor(AuthenticatorCodeUse.AccountSettings, WrongCode);

        _ = Record.Exception(verify);

        Assert.True(session.IsActiveAt(_now));
    }

    [Fact]
    public void Verify_CodeToLogInThatLocks_KeepsTheSessionOpen()
    {
        Account account = PrepareTheCodeThatLocks(EarlierTimeStep);
        Session session = AddSession(account);
        Action verify = CreateVerifyFor(AuthenticatorCodeUse.LogIn, WrongCode);

        _ = Record.Exception(verify);

        Assert.True(session.IsActiveAt(_now));
    }

    [Fact]
    public void Verify_CodeToLogInThatLocks_KeepsTheChannelsOpen()
    {
        PrepareTheCodeThatLocks(EarlierTimeStep);
        Action verify = CreateVerifyFor(AuthenticatorCodeUse.LogIn, WrongCode);

        _ = Record.Exception(verify);

        _sessionChannelCloser.DidNotReceiveWithAnyArgs().CloseAccountChannels(default);
    }

    [Fact]
    public void Verify_AfterExpiry_ThrowsInvalidVerificationException()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);

        Action verify = CreateVerify(_afterExpiry, FakeTwoFactorProvider.ValidCode);

        Assert.Throws<InvalidVerificationException>(verify);
    }

    [Fact]
    public void Verify_AfterExpiry_RecordsTwoFactorFailed()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        Action verify = CreateVerify(_afterExpiry, FakeTwoFactorProvider.ValidCode);

        _ = Record.Exception(verify);

        IEnumerable<AccessLogResult> recordedResults =
            _unitOfWork.AccessLogRepository.AccessLogs.Select(accessLog => accessLog.Result);
        Assert.Equal([AccessLogResult.TwoFactorFailed], recordedResults);
    }

    [Fact]
    public void Verify_AfterExpiryWithAPendingEmailCode_InvalidatesTheEmailCode()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        SendEmailCode(EmailCodeUse.LogIn, _now);
        Action verify = CreateVerify(_afterExpiry, FakeTwoFactorProvider.ValidCode);

        _ = Record.Exception(verify);

        Assert.Equal(VerificationStatus.Invalidated, FindEmailCode().Status);
    }

    [Fact]
    public void Verify_UsedVerification_ThrowsInvalidVerificationException()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        Action firstVerify = CreateVerify(_now, FakeTwoFactorProvider.ValidCode);
        firstVerify();

        Action secondVerify = CreateVerify(_now, FakeTwoFactorProvider.ValidCode);

        Assert.Throws<InvalidVerificationException>(secondVerify);
    }

    [Fact]
    public void Verify_LockedAccount_ThrowsAccountLocked()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        RecordFailedLogins(account, FailuresThatLock);
        Action verify = CreateVerify(_now, FakeTwoFactorProvider.ValidCode);

        Exception? exception = Record.Exception(verify);

        var restriction = exception as AccountRestrictedException;
        Assert.Equal(AccountRestriction.Locked, restriction?.Restriction);
    }

    [Fact]
    public void Verify_LockedAccountWithAPendingEmailCode_InvalidatesTheEmailCode()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        SendEmailCode(EmailCodeUse.LogIn, _now);
        RecordFailedLogins(account, FailuresThatLock);
        Action verify = CreateVerify(_now, FakeTwoFactorProvider.ValidCode);

        _ = Record.Exception(verify);

        Assert.Equal(VerificationStatus.Invalidated, FindEmailCode().Status);
    }

    [Fact]
    public void SendEmailCode_OpenStep_EmailsTheAddressOfTheAccount()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);

        SendEmailCode(EmailCodeUse.LogIn, _now);

        _emailSender.Received(1).Send(Arg.Is<VerificationEmail>(email => email.Recipient == Email));
    }

    [Fact]
    public void SendEmailCode_OpenStep_EmailsTheCode()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);

        SendEmailCode(EmailCodeUse.LogIn, _now);

        _emailSender.Received(1).Send(Arg.Is<VerificationEmail>(email => email.Code == EmailCode));
    }

    [Fact]
    public void SendEmailCode_OpenStep_GreetsThePlayerByNickname()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);

        SendEmailCode(EmailCodeUse.LogIn, _now);

        _emailSender.Received(1).Send(Arg.Is<VerificationEmail>(email => email.Nickname == Nickname));
    }

    [Fact]
    public void SendEmailCode_OpenStep_WritesInThePreferredLanguage()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);

        SendEmailCode(EmailCodeUse.LogIn, _now);

        _emailSender.Received(1).Send(Arg.Is<VerificationEmail>(email => email.Language == account.PreferredLanguage));
    }

    [Fact]
    public void SendEmailCode_UnknownUse_ThrowsArgumentOutOfRangeException()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);

        Action sendEmailCode = CreateSendEmailCode(UnknownUse, _now);

        Assert.Throws<ArgumentOutOfRangeException>(sendEmailCode);
    }

    [Fact]
    public void SendEmailCode_UnknownUse_KeepsTheSendingTime()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        Action sendEmailCode = CreateSendEmailCode(UnknownUse, _now);

        _ = Record.Exception(sendEmailCode);

        Assert.Null(account.LastVerificationSentAt);
    }

    [Theory]
    [InlineData(EmailCodeUse.LogIn, VerificationEmailKind.LogIn)]
    [InlineData(EmailCodeUse.TwoFactorRemoval, VerificationEmailKind.TwoFactorRemoval)]
    public void SendEmailCode_EachUse_EmailsItsKind(EmailCodeUse use, VerificationEmailKind expectedKind)
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);

        SendEmailCode(use, _now);

        _emailSender.Received(1).Send(Arg.Is<VerificationEmail>(email => email.Kind == expectedKind));
    }

    [Theory]
    [InlineData(EmailCodeUse.LogIn, AccessLogResult.LoginEmailCodeSent)]
    [InlineData(EmailCodeUse.TwoFactorRemoval, AccessLogResult.RemovalEmailCodeSent)]
    public void SendEmailCode_EachUse_RecordsItsSentResult(EmailCodeUse use, AccessLogResult expectedResult)
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);

        SendEmailCode(use, _now);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[0];
        Assert.Equal(expectedResult, accessLog.Result);
    }

    [Fact]
    public void SendEmailCode_OpenStep_StoresAPendingCodeThatExpiresWithTheStep()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        (VerificationStatus Status, DateTime ExpiresAt) expectedCode = (VerificationStatus.Pending, _expectedExpiry);

        SendEmailCode(EmailCodeUse.LogIn, _now);

        VerificationCode emailCode = FindEmailCode();
        Assert.Equal(expectedCode, (emailCode.Status, emailCode.ExpiresAt));
    }

    [Fact]
    public void SendEmailCode_OpenStep_RecordsTheSendingTime()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);

        SendEmailCode(EmailCodeUse.LogIn, _now);

        Assert.Equal(_now, account.LastVerificationSentAt);
    }

    [Fact]
    public void SendEmailCode_AMinuteAfterTheLast_LeavesOnlyTheNewCodePending()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        SendEmailCode(EmailCodeUse.LogIn, _now);

        SendEmailCode(EmailCodeUse.LogIn, _minuteLater);

        IReadOnlyList<VerificationCode> pendingCodes =
            _unitOfWork.VerificationCodes.ListPending(account.AccountId, VerificationPurpose.EmailCode);
        Assert.Single(pendingCodes);
    }

    [Fact]
    public void SendEmailCode_LastSecondOfTheMinute_ThrowsTooSoonWithOneSecondLeft()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        SendEmailCode(EmailCodeUse.LogIn, _now);
        Action sendEmailCode = CreateSendEmailCode(EmailCodeUse.LogIn, _lastSecondOfTheMinute);
        (EmailCodeNotSentReason?, int?) expectedRejection = (EmailCodeNotSentReason.TooSoon, OneSecondLeft);

        Exception? exception = Record.Exception(sendEmailCode);

        var notSent = exception as EmailCodeNotSentException;
        Assert.Equal(expectedRejection, (notSent?.Reason, notSent?.RemainingSeconds));
    }

    [Fact]
    public void SendEmailCode_WithinTheMinute_DoesNotEmailAgain()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        SendEmailCode(EmailCodeUse.LogIn, _now);
        Action sendEmailCode = CreateSendEmailCode(EmailCodeUse.LogIn, _lastSecondOfTheMinute);

        _ = Record.Exception(sendEmailCode);

        _emailSender.ReceivedWithAnyArgs(1).Send(default!);
    }

    [Fact]
    public void SendEmailCode_AnotherRequestSentFirst_ThrowsTooSoonForTheWholeMinute()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        _unitOfWork.SaveFailure = new ConcurrentChangeException();
        Action sendEmailCode = CreateSendEmailCode(EmailCodeUse.LogIn, _now);
        (EmailCodeNotSentReason?, int?) expectedRejection = (EmailCodeNotSentReason.TooSoon, SecondsInTheMinute);

        Exception? exception = Record.Exception(sendEmailCode);

        var notSent = exception as EmailCodeNotSentException;
        Assert.Equal(expectedRejection, (notSent?.Reason, notSent?.RemainingSeconds));
    }

    [Fact]
    public void SendEmailCode_MailFails_ThrowsDeliveryFailedWithoutWait()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        _emailSender.WhenForAnyArgs(sender => sender.Send(default!)).Throw(new VerificationEmailException());
        Action sendEmailCode = CreateSendEmailCode(EmailCodeUse.LogIn, _now);
        (EmailCodeNotSentReason?, int?) expectedRejection = (EmailCodeNotSentReason.DeliveryFailed, NoWaitSeconds);

        Exception? exception = Record.Exception(sendEmailCode);

        var notSent = exception as EmailCodeNotSentException;
        Assert.Equal(expectedRejection, (notSent?.Reason, notSent?.RemainingSeconds));
    }

    [Fact]
    public void SendEmailCode_MailFails_KeepsTheEarlierCode()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        SendEmailCode(EmailCodeUse.LogIn, _now);
        VerificationCode earlierCode = FindEmailCode();
        _emailSender.WhenForAnyArgs(sender => sender.Send(default!)).Throw(new VerificationEmailException());
        Action sendEmailCode = CreateSendEmailCode(EmailCodeUse.LogIn, _minuteLater);

        _ = Record.Exception(sendEmailCode);

        Assert.Equal(VerificationStatus.Pending, earlierCode.Status);
    }

    [Fact]
    public void SendEmailCode_FirstMailFails_StoresNoCode()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        _emailSender.WhenForAnyArgs(sender => sender.Send(default!)).Throw(new VerificationEmailException());
        Action sendEmailCode = CreateSendEmailCode(EmailCodeUse.LogIn, _now);

        _ = Record.Exception(sendEmailCode);

        IReadOnlyList<VerificationCode> pendingCodes =
            _unitOfWork.VerificationCodes.ListPending(account.AccountId, VerificationPurpose.EmailCode);
        Assert.Empty(pendingCodes);
    }

    [Fact]
    public void SendEmailCode_MailFails_RestoresThePreviousSendingTime()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        SendEmailCode(EmailCodeUse.LogIn, _now);
        _emailSender.WhenForAnyArgs(sender => sender.Send(default!)).Throw(new VerificationEmailException());
        Action sendEmailCode = CreateSendEmailCode(EmailCodeUse.LogIn, _minuteLater);

        _ = Record.Exception(sendEmailCode);

        Assert.Equal(_now, account.LastVerificationSentAt);
    }

    [Theory]
    [InlineData(EmailCodeUse.LogIn, AccessLogResult.LoginEmailCodeNotSent)]
    [InlineData(EmailCodeUse.TwoFactorRemoval, AccessLogResult.RemovalEmailCodeNotSent)]
    public void SendEmailCode_MailFailsForEachUse_RecordsItsNotSentResult(EmailCodeUse use, AccessLogResult expectedResult)
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        _emailSender.WhenForAnyArgs(sender => sender.Send(default!)).Throw(new VerificationEmailException());
        Action sendEmailCode = CreateSendEmailCode(use, _now);

        _ = Record.Exception(sendEmailCode);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[0];
        Assert.Equal(expectedResult, accessLog.Result);
    }

    [Fact]
    public void SendEmailCode_MailFails_LeavesTheNewCodeUnusable()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        _emailSender.WhenForAnyArgs(sender => sender.Send(default!)).Throw(new VerificationEmailException());
        Action sendEmailCode = CreateSendEmailCode(EmailCodeUse.LogIn, _now);
        _ = Record.Exception(sendEmailCode);
        Action verifyEmailCode = CreateVerifyEmailCode(EmailCode, EmailCodeUse.LogIn);

        Exception? exception = Record.Exception(verifyEmailCode);

        var rejection = exception as TwoFactorCodeRejectedException;
        Assert.Equal(TwoFactorCodeRejection.WrongCode, rejection?.Rejection);
    }

    [Fact]
    public void SendEmailCode_AnotherRequestSentFirst_DoesNotEmail()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        _unitOfWork.SaveFailure = new ConcurrentChangeException();
        Action sendEmailCode = CreateSendEmailCode(EmailCodeUse.LogIn, _now);

        _ = Record.Exception(sendEmailCode);

        _emailSender.DidNotReceiveWithAnyArgs().Send(default!);
    }

    [Fact]
    public void SendEmailCode_SentEmail_ReadsTheAccountAgainBeforeSavingTheCode()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);

        SendEmailCode(EmailCodeUse.LogIn, _now);

        Assert.Equal(OneDiscard, _unitOfWork.DiscardCount);
    }

    [Fact]
    public void SendEmailCode_SentEmail_SavesTheCodeInATransaction()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);

        SendEmailCode(EmailCodeUse.LogIn, _now);

        Assert.Equal(OneTransaction, _unitOfWork.CompletedTransactionCount);
    }

    [Fact]
    public void SendEmailCode_StepClosedWhileSending_ThrowsInvalidVerificationException()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        _emailSender.WhenForAnyArgs(sender => sender.Send(default!)).Do(AbandonTheStep);
        Action sendEmailCode = CreateSendEmailCode(EmailCodeUse.LogIn, _now);

        Assert.Throws<InvalidVerificationException>(sendEmailCode);
    }

    [Fact]
    public void SendEmailCode_StepClosedWhileSending_StoresNoCode()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        _emailSender.WhenForAnyArgs(sender => sender.Send(default!)).Do(AbandonTheStep);
        Action sendEmailCode = CreateSendEmailCode(EmailCodeUse.LogIn, _now);

        _ = Record.Exception(sendEmailCode);

        IReadOnlyList<VerificationCode> pendingCodes =
            _unitOfWork.VerificationCodes.ListPending(account.AccountId, VerificationPurpose.EmailCode);
        Assert.Empty(pendingCodes);
    }

    [Fact]
    public void SendEmailCode_StepClosedWhileWaitingForTheAccount_ThrowsInvalidVerificationException()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        _unitOfWork.AccountRepository.WhenLocking = CancelTheStep;
        Action sendEmailCode = CreateSendEmailCode(EmailCodeUse.LogIn, _now);

        Assert.Throws<InvalidVerificationException>(sendEmailCode);
    }

    [Fact]
    public void SendEmailCode_EarlierCode_LocksTheAccountBeforeClosingIt()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        SendEmailCode(EmailCodeUse.LogIn, _now);
        _unitOfWork.AccountRepository.WhenLocking = RecordEmailCodeStatus;

        SendEmailCode(EmailCodeUse.LogIn, _minuteLater);

        Assert.Equal(VerificationStatus.Pending, _codeStatusWhenLocking);
    }

    [Fact]
    public void SendEmailCode_EarlierCode_SavesItClosedBeforeAddingTheNewOne()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        SendEmailCode(EmailCodeUse.LogIn, _now);
        _unitOfWork.WhenSaving = CountPendingEmailCodes;

        SendEmailCode(EmailCodeUse.LogIn, _minuteLater);

        Assert.Contains(NoPendingCodes, _pendingCountsWhenSaving);
    }

    [Fact]
    public void SendEmailCode_AnotherChangeWhileSavingTheCode_SavesItOnTheSecondTry()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        _emailSender.WhenForAnyArgs(sender => sender.Send(default!)).Do(FailTheNextSave);

        SendEmailCode(EmailCodeUse.LogIn, _now);

        Assert.Equal(VerificationStatus.Pending, FindEmailCode().Status);
    }

    [Fact]
    public void SendEmailCode_UnknownToken_ThrowsInvalidVerificationException()
    {
        AddTwoFactorAccount(EarlierTimeStep);

        Action sendEmailCode = CreateSendEmailCode(EmailCodeUse.LogIn, _now);

        Assert.Throws<InvalidVerificationException>(sendEmailCode);
    }

    [Fact]
    public void SendEmailCode_AfterExpiry_ThrowsInvalidVerificationException()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);

        Action sendEmailCode = CreateSendEmailCode(EmailCodeUse.LogIn, _afterExpiry);

        Assert.Throws<InvalidVerificationException>(sendEmailCode);
    }

    [Fact]
    public void SendEmailCode_StepToTurnOnTheSecondFactor_ThrowsInvalidVerificationException()
    {
        Account account = AddActiveAccount();
        _verifier.StartSetup(account, _now);

        Action sendEmailCode = CreateSendEmailCode(EmailCodeUse.LogIn, _now);

        Assert.Throws<InvalidVerificationException>(sendEmailCode);
    }

    [Fact]
    public void SendEmailCode_StepToTurnOnTheSecondFactor_DoesNotEmail()
    {
        Account account = AddActiveAccount();
        _verifier.StartSetup(account, _now);
        Action sendEmailCode = CreateSendEmailCode(EmailCodeUse.LogIn, _now);

        _ = Record.Exception(sendEmailCode);

        _emailSender.DidNotReceiveWithAnyArgs().Send(default!);
    }

    [Fact]
    public void SendEmailCode_LockedAccount_ThrowsAccountLocked()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        RecordFailedLogins(account, FailuresThatLock);
        Action sendEmailCode = CreateSendEmailCode(EmailCodeUse.LogIn, _now);

        Exception? exception = Record.Exception(sendEmailCode);

        var restriction = exception as AccountRestrictedException;
        Assert.Equal(AccountRestriction.Locked, restriction?.Restriction);
    }

    [Fact]
    public void SendEmailCode_LockedAccount_RecordsAccountLocked()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        RecordFailedLogins(account, FailuresThatLock);
        Action sendEmailCode = CreateSendEmailCode(EmailCodeUse.LogIn, _now);

        _ = Record.Exception(sendEmailCode);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[0];
        Assert.Equal(AccessLogResult.AccountLocked, accessLog.Result);
    }

    [Fact]
    public void SendEmailCode_LockedAccount_InvalidatesTheStep()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        RecordFailedLogins(account, FailuresThatLock);
        Action sendEmailCode = CreateSendEmailCode(EmailCodeUse.LogIn, _now);

        _ = Record.Exception(sendEmailCode);

        VerificationCode twoFactorStep = _unitOfWork.VerificationCodeRepository.VerificationCodes[0];
        Assert.Equal(VerificationStatus.Invalidated, twoFactorStep.Status);
    }

    [Fact]
    public void VerifyEmailCode_RightCode_ReturnsTheAccount()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        SendEmailCode(EmailCodeUse.LogIn, _now);
        EnteredEmailCode enteredCode = CreateEnteredCode(EmailCode, EmailCodeUse.LogIn);

        Account verifiedAccount = _verifier.VerifyEmailCode(enteredCode, _connection, _now);

        Assert.Same(account, verifiedAccount);
    }

    [Fact]
    public void VerifyEmailCode_RightCode_MarksTheStepAndTheCodeUsed()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        SendEmailCode(EmailCodeUse.LogIn, _now);
        EnteredEmailCode enteredCode = CreateEnteredCode(EmailCode, EmailCodeUse.LogIn);
        (VerificationStatus, VerificationStatus) expectedStatuses = (VerificationStatus.Used, VerificationStatus.Used);

        _verifier.VerifyEmailCode(enteredCode, _connection, _now);

        VerificationCode twoFactorStep = _unitOfWork.VerificationCodeRepository.VerificationCodes[0];
        Assert.Equal(expectedStatuses, (twoFactorStep.Status, FindEmailCode().Status));
    }

    [Fact]
    public void VerifyEmailCode_RightCodeAfterTwoWrongOnes_ClearsTheWrongCodes()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        FailTwoCodesInANewStep(account);
        _verifier.Start(account, _now);
        SendEmailCode(EmailCodeUse.LogIn, _now);
        EnteredEmailCode enteredCode = CreateEnteredCode(EmailCode, EmailCodeUse.LogIn);

        _verifier.VerifyEmailCode(enteredCode, _connection, _now);

        Assert.Equal(NoWrongCodes, account.FailedTwoFactorCodeCount);
    }

    [Fact]
    public void VerifyEmailCode_LastSecondOfTheStep_ReturnsTheAccount()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        SendEmailCode(EmailCodeUse.LogIn, _now);
        EnteredEmailCode enteredCode = CreateEnteredCode(EmailCode, EmailCodeUse.LogIn);
        DateTime lastSecond = _expectedExpiry.AddSeconds(-OneSecondLeft);

        Account verifiedAccount = _verifier.VerifyEmailCode(enteredCode, _connection, lastSecond);

        Assert.Same(account, verifiedAccount);
    }

    [Fact]
    public void VerifyEmailCode_WrongCode_LeavesTwoAttempts()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        SendEmailCode(EmailCodeUse.LogIn, _now);
        Action verifyEmailCode = CreateVerifyEmailCode(WrongCode, EmailCodeUse.LogIn);

        Exception? exception = Record.Exception(verifyEmailCode);

        var rejection = exception as TwoFactorCodeRejectedException;
        Assert.Equal(TwoAttemptsLeft, rejection?.RemainingAttempts);
    }

    [Theory]
    [InlineData(EmailCodeUse.LogIn, AccessLogResult.LoginEmailCodeRejected)]
    [InlineData(EmailCodeUse.TwoFactorRemoval, AccessLogResult.RemovalEmailCodeRejected)]
    public void VerifyEmailCode_WrongCodeForEachUse_RecordsItsRejectedResult(EmailCodeUse use, AccessLogResult expectedResult)
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        SendEmailCode(use, _now);
        Action verifyEmailCode = CreateVerifyEmailCode(WrongCode, use);

        _ = Record.Exception(verifyEmailCode);

        AccessLog accessLog = _unitOfWork.AccessLogRepository.AccessLogs[^1];
        Assert.Equal(expectedResult, accessLog.Result);
    }

    [Fact]
    public void VerifyEmailCode_WrongCode_SavesTheRejectionWithItsCount()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        SendEmailCode(EmailCodeUse.LogIn, _now);
        int savesBeforeVerifying = _unitOfWork.SaveCount;
        Action verifyEmailCode = CreateVerifyEmailCode(WrongCode, EmailCodeUse.LogIn);

        _ = Record.Exception(verifyEmailCode);

        Assert.Equal(savesBeforeVerifying + OneSave, _unitOfWork.SaveCount);
    }

    [Fact]
    public void VerifyEmailCode_UnknownToken_ThrowsInvalidVerificationException()
    {
        AddTwoFactorAccount(EarlierTimeStep);

        Action verifyEmailCode = CreateVerifyEmailCode(EmailCode, EmailCodeUse.LogIn);

        Assert.Throws<InvalidVerificationException>(verifyEmailCode);
    }

    [Fact]
    public void VerifyEmailCode_WrongCodeWithAnUnknownUse_ThrowsArgumentOutOfRangeException()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);

        Action verifyEmailCode = CreateVerifyEmailCode(WrongCode, UnknownUse);

        Assert.Throws<ArgumentOutOfRangeException>(verifyEmailCode);
    }

    [Fact]
    public void VerifyEmailCode_NoCodeAsked_ThrowsWrongCode()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        Action verifyEmailCode = CreateVerifyEmailCode(EmailCode, EmailCodeUse.LogIn);

        Exception? exception = Record.Exception(verifyEmailCode);

        var rejection = exception as TwoFactorCodeRejectedException;
        Assert.Equal(TwoFactorCodeRejection.WrongCode, rejection?.Rejection);
    }

    [Fact]
    public void VerifyEmailCode_CodeOfAnEarlierStep_ThrowsWrongCode()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        SendEmailCode(EmailCodeUse.LogIn, _now);
        _verifier.Start(account, _now);
        Action verifyEmailCode = CreateVerifyEmailCode(EmailCode, EmailCodeUse.LogIn);

        Exception? exception = Record.Exception(verifyEmailCode);

        var rejection = exception as TwoFactorCodeRejectedException;
        Assert.Equal(TwoFactorCodeRejection.WrongCode, rejection?.Rejection);
    }

    [Fact]
    public void VerifyEmailCode_CodeLeftFromAnEarlierStepThatExpired_ThrowsWrongCode()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        _verifier.Start(account, _secondStepStart);
        AddEmailCodeOfTheFirstStep(account);
        EnteredEmailCode enteredCode = CreateEnteredCode(EmailCode, EmailCodeUse.LogIn);
        Action verifyEmailCode = () => _verifier.VerifyEmailCode(enteredCode, _connection, _expectedExpiry);

        Exception? exception = Record.Exception(verifyEmailCode);

        var rejection = exception as TwoFactorCodeRejectedException;
        Assert.Equal(TwoFactorCodeRejection.WrongCode, rejection?.Rejection);
    }

    [Fact]
    public void VerifyEmailCode_ThirdWrongCode_ThrowsAttemptsExhausted()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        SendEmailCode(EmailCodeUse.LogIn, _now);
        Action verifyEmailCode = CreateVerifyEmailCode(WrongCode, EmailCodeUse.LogIn);
        _ = Record.Exception(verifyEmailCode);
        _ = Record.Exception(verifyEmailCode);

        Exception? exception = Record.Exception(verifyEmailCode);

        var rejection = exception as TwoFactorCodeRejectedException;
        Assert.Equal(TwoFactorCodeRejection.AttemptsExhausted, rejection?.Rejection);
    }

    [Fact]
    public void VerifyEmailCode_ThirdWrongCode_RecordsEachRejectionAndTheFailure()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        SendEmailCode(EmailCodeUse.LogIn, _now);
        Action verifyEmailCode = CreateVerifyEmailCode(WrongCode, EmailCodeUse.LogIn);
        _ = Record.Exception(verifyEmailCode);
        _ = Record.Exception(verifyEmailCode);

        _ = Record.Exception(verifyEmailCode);

        IEnumerable<AccessLogResult> results = _unitOfWork.AccessLogRepository.AccessLogs.Select(log => log.Result);
        Assert.Equal(_exhaustedByEmailResults, results);
    }

    [Fact]
    public void VerifyEmailCode_ThirdWrongCode_InvalidatesTheEmailCode()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        SendEmailCode(EmailCodeUse.LogIn, _now);
        Action verifyEmailCode = CreateVerifyEmailCode(WrongCode, EmailCodeUse.LogIn);
        _ = Record.Exception(verifyEmailCode);
        _ = Record.Exception(verifyEmailCode);

        _ = Record.Exception(verifyEmailCode);

        Assert.Equal(VerificationStatus.Invalidated, FindEmailCode().Status);
    }

    [Fact]
    public void VerifyEmailCode_OneWrongAppCodeAndTwoWrongEmailCodes_ThrowsAttemptsExhausted()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        SendEmailCode(EmailCodeUse.LogIn, _now);
        Action verify = CreateVerify(_now, WrongCode);
        Action verifyEmailCode = CreateVerifyEmailCode(WrongCode, EmailCodeUse.LogIn);
        _ = Record.Exception(verify);
        _ = Record.Exception(verifyEmailCode);

        Exception? exception = Record.Exception(verifyEmailCode);

        var rejection = exception as TwoFactorCodeRejectedException;
        Assert.Equal(TwoFactorCodeRejection.AttemptsExhausted, rejection?.Rejection);
    }

    [Fact]
    public void VerifyEmailCode_ThirdWrongCodeAfterTwoFailures_ThrowsAccountLocked()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        RecordFailedLogins(account, FailuresBeforeLock);
        _verifier.Start(account, _now);
        SendEmailCode(EmailCodeUse.LogIn, _now);
        Action verifyEmailCode = CreateVerifyEmailCode(WrongCode, EmailCodeUse.LogIn);
        _ = Record.Exception(verifyEmailCode);
        _ = Record.Exception(verifyEmailCode);

        Exception? exception = Record.Exception(verifyEmailCode);

        var restriction = exception as AccountRestrictedException;
        Assert.Equal(AccountRestriction.Locked, restriction?.Restriction);
    }

    [Fact]
    public void VerifyEmailCode_CodeFromSettingsThatLocks_ClosesTheSession()
    {
        Account account = PrepareTheCodeThatLocks(EarlierTimeStep);
        Session session = AddSession(account);
        Action verifyEmailCode = CreateVerifyEmailCode(WrongCode, EmailCodeUse.TwoFactorRemoval);

        _ = Record.Exception(verifyEmailCode);

        Assert.Equal(SessionCloseReason.CredentialsChanged, session.CloseReason);
    }

    [Fact]
    public void VerifyEmailCode_CodeToLogInThatLocks_KeepsTheSessionOpen()
    {
        Account account = PrepareTheCodeThatLocks(EarlierTimeStep);
        Session session = AddSession(account);
        Action verifyEmailCode = CreateVerifyEmailCode(WrongCode, EmailCodeUse.LogIn);

        _ = Record.Exception(verifyEmailCode);

        Assert.True(session.IsActiveAt(_now));
    }

    [Fact]
    public void VerifyEmailCode_ThirdWrongCodeAcrossTwoSteps_CountsTheFailure()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        FailTwoCodesInANewStep(account);
        _verifier.Start(account, _now);
        Action verifyEmailCode = CreateVerifyEmailCode(WrongCode, EmailCodeUse.LogIn);

        _ = Record.Exception(verifyEmailCode);

        Assert.Equal(OneFailure, account.FailedLoginCount);
    }

    [Fact]
    public void VerifyEmailCode_WrongCodeThatLocksMidStep_InvalidatesTheEmailCode()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        RecordFailedLogins(account, FailuresBeforeLock);
        FailTwoCodesInANewStep(account);
        _verifier.Start(account, _now);
        SendEmailCode(EmailCodeUse.LogIn, _now);
        Action verifyEmailCode = CreateVerifyEmailCode(WrongCode, EmailCodeUse.LogIn);

        _ = Record.Exception(verifyEmailCode);

        Assert.Equal(VerificationStatus.Invalidated, FindEmailCode().Status);
    }

    [Fact]
    public void VerifyEmailCode_SecondTime_ThrowsInvalidVerificationException()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        SendEmailCode(EmailCodeUse.LogIn, _now);
        Action verifyEmailCode = CreateVerifyEmailCode(EmailCode, EmailCodeUse.LogIn);
        verifyEmailCode();

        Exception? exception = Record.Exception(verifyEmailCode);

        Assert.IsType<InvalidVerificationException>(exception);
    }

    [Fact]
    public void VerifyEmailCode_AfterExpiry_InvalidatesTheEmailCode()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        SendEmailCode(EmailCodeUse.LogIn, _now);
        EnteredEmailCode enteredCode = CreateEnteredCode(EmailCode, EmailCodeUse.LogIn);
        Action verifyEmailCode = () => _verifier.VerifyEmailCode(enteredCode, _connection, _afterExpiry);

        _ = Record.Exception(verifyEmailCode);

        Assert.Equal(VerificationStatus.Invalidated, FindEmailCode().Status);
    }

    [Fact]
    public void VerifyEmailCode_AfterExpiry_RecordsTwoFactorFailed()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        EnteredEmailCode enteredCode = CreateEnteredCode(EmailCode, EmailCodeUse.LogIn);
        Action verifyEmailCode = () => _verifier.VerifyEmailCode(enteredCode, _connection, _afterExpiry);

        _ = Record.Exception(verifyEmailCode);

        IEnumerable<AccessLogResult> recordedResults =
            _unitOfWork.AccessLogRepository.AccessLogs.Select(accessLog => accessLog.Result);
        Assert.Equal([AccessLogResult.TwoFactorFailed], recordedResults);
    }

    [Fact]
    public void VerifyEmailCode_LockedAccount_ThrowsAccountLocked()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        SendEmailCode(EmailCodeUse.LogIn, _now);
        RecordFailedLogins(account, FailuresThatLock);
        Action verifyEmailCode = CreateVerifyEmailCode(EmailCode, EmailCodeUse.LogIn);

        Exception? exception = Record.Exception(verifyEmailCode);

        var restriction = exception as AccountRestrictedException;
        Assert.Equal(AccountRestriction.Locked, restriction?.Restriction);
    }

    [Fact]
    public void Cancel_StepWithAnEmailCode_InvalidatesBoth()
    {
        Account account = AddTwoFactorAccount(EarlierTimeStep);
        _verifier.Start(account, _now);
        SendEmailCode(EmailCodeUse.LogIn, _now);
        VerificationCode twoFactorStep = _unitOfWork.VerificationCodeRepository.VerificationCodes[0];
        (VerificationStatus, VerificationStatus) expectedStatuses =
            (VerificationStatus.Invalidated, VerificationStatus.Invalidated);

        _verifier.Cancel(twoFactorStep);

        Assert.Equal(expectedStatuses, (twoFactorStep.Status, FindEmailCode().Status));
    }

    private Account AddTwoFactorAccount(long lastUsedTimeStep)
    {
        Account account = AddActiveAccount();
        account.StartTwoFactorSetup(FakeTwoFactorProvider.StoredSecret);
        account.RecordTwoFactorStep(lastUsedTimeStep);
        account.EnableTwoFactor();
        return account;
    }

    private Account AddActiveAccount()
    {
        Account account = AccountSampleFactory.CreatePending(Nickname, Email);
        account.Activate();
        _unitOfWork.AccountRepository.AddAccount(account);
        return account;
    }

    private void FailTwoCodesInANewStep(Account account)
    {
        _verifier.Start(account, _now);
        Action verify = CreateVerify(_now, WrongCode);
        _ = Record.Exception(verify);
        _ = Record.Exception(verify);
    }

    private Action CreateVerify(DateTime now, string code)
    {
        EnteredAuthenticatorCode enteredCode = CreateAuthenticatorCode(code, AuthenticatorCodeUse.LogIn);
        return () => _verifier.Verify(enteredCode, _connection, now);
    }

    private Action CreateVerifyFor(AuthenticatorCodeUse use, string code)
    {
        EnteredAuthenticatorCode enteredCode = CreateAuthenticatorCode(code, use);
        return () => _verifier.Verify(enteredCode, _connection, _now);
    }

    private static EnteredAuthenticatorCode CreateAuthenticatorCode(string code, AuthenticatorCodeUse use)
    {
        var answer = new VerificationAnswer(FakeSessionTokenGenerator.Token, code);
        return new EnteredAuthenticatorCode(answer, use);
    }

    private Session AddSession(Account account)
    {
        var session = new Session(account.AccountId, _sessionTokenHash, _now, _connection);
        _unitOfWork.SessionRepository.Add(session);
        return session;
    }

    private Account PrepareTheCodeThatLocks(long lastUsedTimeStep)
    {
        Account account = AddTwoFactorAccount(lastUsedTimeStep);
        RecordFailedLogins(account, FailuresBeforeLock);
        FailTwoCodesInANewStep(account);
        _verifier.Start(account, _now);
        return account;
    }

    private void SendEmailCode(EmailCodeUse use, DateTime now)
    {
        var requestedCode = new RequestedEmailCode(FakeSessionTokenGenerator.Token, use);
        _verifier.SendEmailCode(requestedCode, _connection, now);
    }

    private Action CreateSendEmailCode(EmailCodeUse use, DateTime now)
    {
        return () => SendEmailCode(use, now);
    }

    private static EnteredEmailCode CreateEnteredCode(string code, EmailCodeUse use)
    {
        return new EnteredEmailCode(FakeSessionTokenGenerator.Token, code, use);
    }

    private Action CreateVerifyEmailCode(string code, EmailCodeUse use)
    {
        EnteredEmailCode enteredCode = CreateEnteredCode(code, use);
        return () => _verifier.VerifyEmailCode(enteredCode, _connection, _now);
    }

    private void AddEmailCodeOfTheFirstStep(Account account)
    {
        byte[] codeHash = new FakeVerificationCodeGenerator().Generate().TokenHash;
        var emailCode = new VerificationCode(
            account.AccountId,
            VerificationPurpose.EmailCode,
            codeHash,
            _now,
            _expectedExpiry);
        _unitOfWork.VerificationCodeRepository.Add(emailCode);
    }

    private VerificationCode FindEmailCode()
    {
        return _unitOfWork.VerificationCodeRepository.VerificationCodes.Last(code => code.Purpose == VerificationPurpose.EmailCode);
    }

    private void AbandonTheStep(CallInfo call)
    {
        CancelTheStep();
    }

    private void CancelTheStep()
    {
        VerificationCode twoFactorStep = _unitOfWork.VerificationCodeRepository.VerificationCodes[0];
        _verifier.Cancel(twoFactorStep);
    }

    private void CountOpenSessions()
    {
        int openSessionCount = _unitOfWork.SessionRepository.Sessions.Count(session => session.EndedAt is null);
        _openSessionCountsWhenSaving.Add(openSessionCount);
    }

    private void RecordSavesWhenClosing(CallInfo call)
    {
        _saveCountWhenClosing = _unitOfWork.SaveCount;
    }

    private void CountPendingEmailCodes()
    {
        int pendingCount = _unitOfWork.VerificationCodeRepository.VerificationCodes.Count(
            code => code.Purpose == VerificationPurpose.EmailCode && code.Status == VerificationStatus.Pending);
        _pendingCountsWhenSaving.Add(pendingCount);
    }

    private void RecordEmailCodeStatus()
    {
        _codeStatusWhenLocking = FindEmailCode().Status;
    }

    private void FailTheNextSave(CallInfo call)
    {
        _unitOfWork.WhenSaving = FailTheSaveOnce;
    }

    private void FailTheSaveOnce()
    {
        _unitOfWork.WhenSaving = null;
        throw new ConcurrentChangeException();
    }

    private static void RecordFailedLogins(Account account, int failureCount)
    {
        for (int failureIndex = 0; failureIndex < failureCount; failureIndex++)
        {
            account.RecordFailedLogin(_now);
        }
    }
}
