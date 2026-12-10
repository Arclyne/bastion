using System;
using System.Security.Cryptography;
using Bastion.Contracts.Accounts;
using Bastion.Contracts.Sessions;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Accounts;
using Bastion.Server.Host.Tests.Fakes;
using CoreWCF;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Bastion.Server.Host.Tests.Accounts;

public sealed class TestTwoFactorService
{
    private const string SessionToken = "open-session-token";
    private const string Password = "Secret#2026";
    private const string CallerAddressOutsideCall = "0.0.0.0";
    private const string VerificationToken = "verification-token";
    private const string AuthenticatorCode = "123456";
    private const string SetupUri = "otpauth://totp/Bastion:luis_quo?secret=JBSWY3DPEHPK3PXP";
    private const string ManualEntryKey = "JBSWY3DPEHPK3PXP";
    private const int LockMinutes = 15;
    private const int RemainingAttempts = 2;
    private const int NoCalls = 0;
    private const TwoFactorRejection UnknownRejection = (TwoFactorRejection)99;
    private const AuthenticatorCodeRejection UnknownCodeRejection = (AuthenticatorCodeRejection)99;

    private static readonly DateTime _now = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _verificationExpiry = new(2026, 12, 9, 18, 5, 0, DateTimeKind.Utc);
    private static readonly ClientConnection _connection = new(CallerAddressOutsideCall, string.Empty, string.Empty);
    private static readonly SessionAttempt _sessionAttempt = new(SessionToken, _connection, _now);
    private static readonly VerificationAnswer _verificationAnswer = new(VerificationToken, AuthenticatorCode);
    private static readonly PendingVerification _pendingVerification = new(VerificationToken, _verificationExpiry);
    private static readonly AuthenticatorAnswer _answer = new()
    {
        VerificationToken = VerificationToken,
        AuthenticatorCode = AuthenticatorCode,
    };

    private readonly FakeTwoFactorSettingsService _twoFactorSettingsService = new();
    private readonly TwoFactorService _twoFactorService;

    public TestTwoFactorService()
    {
        var clock = new FixedTimeProvider(_now);
        _twoFactorService = new TwoFactorService(_twoFactorSettingsService, clock);
    }

    public static TheoryData<TwoFactorRejection, TwoFactorRejectionReason> Rejections => new()
    {
        { TwoFactorRejection.WrongPassword, TwoFactorRejectionReason.WrongPassword },
        { TwoFactorRejection.AlreadyEnabled, TwoFactorRejectionReason.AlreadyEnabled },
        { TwoFactorRejection.AlreadyDisabled, TwoFactorRejectionReason.AlreadyDisabled },
    };

    public static TheoryData<AuthenticatorCodeRejection, TwoFactorRejectionReason> CodeRejections => new()
    {
        { AuthenticatorCodeRejection.WrongCode, TwoFactorRejectionReason.WrongCode },
        { AuthenticatorCodeRejection.AttemptsExhausted, TwoFactorRejectionReason.AttemptsExhausted },
        { AuthenticatorCodeRejection.CodeAlreadyUsed, TwoFactorRejectionReason.CodeAlreadyUsed },
    };

    [Fact]
    public void IsTwoFactorEnabled_SessionToken_AsksWithSameTokenAndClockTime()
    {
        _twoFactorService.IsTwoFactorEnabled(SessionToken);

        Assert.Equal((SessionToken, _now), SummarizeEnabledQuery());
    }

    [Fact]
    public void IsTwoFactorEnabled_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action isTwoFactorEnabled = () => _twoFactorService.IsTwoFactorEnabled(null);

        Assert.Throws<FaultException<InvalidSessionFault>>(isTwoFactorEnabled);
    }

    [Fact]
    public void IsTwoFactorEnabled_InvalidSession_ThrowsInvalidSessionFault()
    {
        _twoFactorSettingsService.Failure = new InvalidSessionException();

        Action isTwoFactorEnabled = () => _twoFactorService.IsTwoFactorEnabled(SessionToken);

        Assert.Throws<FaultException<InvalidSessionFault>>(isTwoFactorEnabled);
    }

    [Fact]
    public void IsTwoFactorEnabled_GuestAccount_ThrowsGuestAccountRejection()
    {
        _twoFactorSettingsService.Failure = new GuestAccountException();

        Action isTwoFactorEnabled = () => _twoFactorService.IsTwoFactorEnabled(SessionToken);

        Assert.Equal(TwoFactorRejectionReason.GuestAccount, RecordRejectionReason(isTwoFactorEnabled));
    }

    [Fact]
    public void IsTwoFactorEnabled_DatabaseFailure_ThrowsUntypedFault()
    {
        _twoFactorSettingsService.Failure = new FakeDbException();

        Action isTwoFactorEnabled = () => _twoFactorService.IsTwoFactorEnabled(SessionToken);

        Assert.Throws<FaultException>(isTwoFactorEnabled);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IsTwoFactorEnabled_ApplicationAnswer_ReturnsSameAnswer(bool isEnabled)
    {
        _twoFactorSettingsService.IsEnabledAnswer = isEnabled;

        bool isTwoFactorEnabled = _twoFactorService.IsTwoFactorEnabled(SessionToken);

        Assert.Equal(isEnabled, isTwoFactorEnabled);
    }

    [Fact]
    public void StartEnablingTwoFactor_Password_AsksWithSameAttemptAndPassword()
    {
        _twoFactorService.StartEnablingTwoFactor(SessionToken, Password);

        Assert.Equal((_sessionAttempt, Password), SummarizePasswordRequest());
    }

    [Fact]
    public void StartEnablingTwoFactor_NullPassword_AsksWithEmptyPassword()
    {
        _twoFactorService.StartEnablingTwoFactor(SessionToken, null);

        Assert.Equal(string.Empty, _twoFactorSettingsService.ReceivedPassword);
    }

    [Fact]
    public void StartEnablingTwoFactor_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action startEnabling = () => _twoFactorService.StartEnablingTwoFactor(null, Password);

        Assert.Throws<FaultException<InvalidSessionFault>>(startEnabling);
    }

    [Fact]
    public void StartEnablingTwoFactor_InvalidSession_ThrowsInvalidSessionFault()
    {
        _twoFactorSettingsService.Failure = new InvalidSessionException();

        Action startEnabling = () => _twoFactorService.StartEnablingTwoFactor(SessionToken, Password);

        Assert.Throws<FaultException<InvalidSessionFault>>(startEnabling);
    }

    [Fact]
    public void StartEnablingTwoFactor_GuestAccount_ThrowsGuestAccountRejection()
    {
        _twoFactorSettingsService.Failure = new GuestAccountException();

        Action startEnabling = () => _twoFactorService.StartEnablingTwoFactor(SessionToken, Password);

        Assert.Equal(TwoFactorRejectionReason.GuestAccount, RecordRejectionReason(startEnabling));
    }

    [Theory]
    [MemberData(nameof(Rejections))]
    public void StartEnablingTwoFactor_Rejected_ThrowsSameRejection(
        TwoFactorRejection rejection,
        TwoFactorRejectionReason expectedReason)
    {
        _twoFactorSettingsService.Failure = new TwoFactorRejectedException(rejection);

        Action startEnabling = () => _twoFactorService.StartEnablingTwoFactor(SessionToken, Password);

        Assert.Equal(expectedReason, RecordRejectionReason(startEnabling));
    }

    [Fact]
    public void StartEnablingTwoFactor_UnknownRejection_ThrowsArgumentOutOfRangeException()
    {
        _twoFactorSettingsService.Failure = new TwoFactorRejectedException(UnknownRejection);

        Action startEnabling = () => _twoFactorService.StartEnablingTwoFactor(SessionToken, Password);

        Assert.Throws<ArgumentOutOfRangeException>(startEnabling);
    }

    [Fact]
    public void StartEnablingTwoFactor_AccountRestricted_ThrowsAccountRestrictedFault()
    {
        _twoFactorSettingsService.Failure = new AccountRestrictedException(AccountRestriction.Locked, LockMinutes);

        Action startEnabling = () => _twoFactorService.StartEnablingTwoFactor(SessionToken, Password);

        Assert.Throws<FaultException<AccountRestrictedFault>>(startEnabling);
    }

    [Fact]
    public void StartEnablingTwoFactor_DatabaseFailure_ThrowsUntypedFault()
    {
        _twoFactorSettingsService.Failure = new FakeDbException();

        Action startEnabling = () => _twoFactorService.StartEnablingTwoFactor(SessionToken, Password);

        Assert.Throws<FaultException>(startEnabling);
    }

    [Fact]
    public void StartEnablingTwoFactor_AuthenticatorSetup_ReturnsSameSetup()
    {
        _twoFactorSettingsService.SetupAnswer = new AuthenticatorSetup(SetupUri, ManualEntryKey, _pendingVerification);

        TwoFactorSetup setup = _twoFactorService.StartEnablingTwoFactor(SessionToken, Password);

        Assert.Equal((SetupUri, ManualEntryKey, VerificationToken, _verificationExpiry), SummarizeSetup(setup));
    }

    [Fact]
    public void CompleteEnablingTwoFactor_Answer_AsksWithSameAttemptAndAnswer()
    {
        _twoFactorService.CompleteEnablingTwoFactor(SessionToken, _answer);

        Assert.Equal((_sessionAttempt, _verificationAnswer), SummarizeAnswerRequest());
    }

    [Fact]
    public void CompleteEnablingTwoFactor_AnswerWithoutValues_AsksWithEmptyValues()
    {
        var answer = new AuthenticatorAnswer();
        var expectedAnswer = new VerificationAnswer(string.Empty, string.Empty);

        _twoFactorService.CompleteEnablingTwoFactor(SessionToken, answer);

        Assert.Equal(expectedAnswer, _twoFactorSettingsService.ReceivedAnswer);
    }

    [Fact]
    public void CompleteEnablingTwoFactor_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action completeEnabling = () => _twoFactorService.CompleteEnablingTwoFactor(null, _answer);

        Assert.Throws<FaultException<InvalidSessionFault>>(completeEnabling);
    }

    [Fact]
    public void CompleteEnablingTwoFactor_NullAnswer_ThrowsInvalidVerificationFault()
    {
        Action completeEnabling = () => _twoFactorService.CompleteEnablingTwoFactor(SessionToken, null);

        Assert.Throws<FaultException<InvalidVerificationFault>>(completeEnabling);
    }

    [Fact]
    public void CompleteEnablingTwoFactor_InvalidSession_ThrowsInvalidSessionFault()
    {
        _twoFactorSettingsService.Failure = new InvalidSessionException();

        Action completeEnabling = () => _twoFactorService.CompleteEnablingTwoFactor(SessionToken, _answer);

        Assert.Throws<FaultException<InvalidSessionFault>>(completeEnabling);
    }

    [Fact]
    public void CompleteEnablingTwoFactor_GuestAccount_ThrowsGuestAccountRejection()
    {
        _twoFactorSettingsService.Failure = new GuestAccountException();

        Action completeEnabling = () => _twoFactorService.CompleteEnablingTwoFactor(SessionToken, _answer);

        Assert.Equal(TwoFactorRejectionReason.GuestAccount, RecordRejectionReason(completeEnabling));
    }

    [Fact]
    public void CompleteEnablingTwoFactor_InvalidVerification_ThrowsInvalidVerificationFault()
    {
        _twoFactorSettingsService.Failure = new InvalidVerificationException();

        Action completeEnabling = () => _twoFactorService.CompleteEnablingTwoFactor(SessionToken, _answer);

        Assert.Throws<FaultException<InvalidVerificationFault>>(completeEnabling);
    }

    [Theory]
    [MemberData(nameof(CodeRejections))]
    public void CompleteEnablingTwoFactor_CodeRejected_ThrowsSameRejectionAndRemainingAttempts(
        AuthenticatorCodeRejection rejection,
        TwoFactorRejectionReason expectedReason)
    {
        _twoFactorSettingsService.Failure = new AuthenticatorCodeRejectedException(rejection, RemainingAttempts);
        Action completeEnabling = () => _twoFactorService.CompleteEnablingTwoFactor(SessionToken, _answer);

        Exception? exception = Record.Exception(completeEnabling);

        var fault = exception as FaultException<TwoFactorRejectedFault>;
        Assert.Equal((expectedReason, RemainingAttempts), (fault?.Detail.Reason, fault?.Detail.RemainingAttempts));
    }

    [Fact]
    public void CompleteEnablingTwoFactor_UnknownCodeRejection_ThrowsArgumentOutOfRangeException()
    {
        _twoFactorSettingsService.Failure = new AuthenticatorCodeRejectedException(
            UnknownCodeRejection,
            RemainingAttempts);

        Action completeEnabling = () => _twoFactorService.CompleteEnablingTwoFactor(SessionToken, _answer);

        Assert.Throws<ArgumentOutOfRangeException>(completeEnabling);
    }

    [Fact]
    public void CompleteEnablingTwoFactor_AccountRestricted_ThrowsAccountRestrictedFault()
    {
        _twoFactorSettingsService.Failure = new AccountRestrictedException(AccountRestriction.Locked, LockMinutes);

        Action completeEnabling = () => _twoFactorService.CompleteEnablingTwoFactor(SessionToken, _answer);

        Assert.Throws<FaultException<AccountRestrictedFault>>(completeEnabling);
    }

    [Fact]
    public void CompleteEnablingTwoFactor_UnreadableAuthenticatorKey_ThrowsUntypedFault()
    {
        _twoFactorSettingsService.Failure = new CryptographicException();

        Action completeEnabling = () => _twoFactorService.CompleteEnablingTwoFactor(SessionToken, _answer);

        Assert.Throws<FaultException>(completeEnabling);
    }

    [Fact]
    public void CompleteEnablingTwoFactor_SaveFailure_ThrowsUntypedFault()
    {
        _twoFactorSettingsService.Failure = new DbUpdateException();

        Action completeEnabling = () => _twoFactorService.CompleteEnablingTwoFactor(SessionToken, _answer);

        Assert.Throws<FaultException>(completeEnabling);
    }

    [Fact]
    public void CompleteEnablingTwoFactor_DatabaseFailure_ThrowsUntypedFault()
    {
        _twoFactorSettingsService.Failure = new FakeDbException();

        Action completeEnabling = () => _twoFactorService.CompleteEnablingTwoFactor(SessionToken, _answer);

        Assert.Throws<FaultException>(completeEnabling);
    }

    [Fact]
    public void CompleteEnablingTwoFactor_DatabaseFailure_KeepsDatabaseMessageOut()
    {
        _twoFactorSettingsService.Failure = new FakeDbException();
        Action completeEnabling = () => _twoFactorService.CompleteEnablingTwoFactor(SessionToken, _answer);

        Exception? exception = Record.Exception(completeEnabling);

        Assert.DoesNotContain(FakeDbException.UnreachableDatabaseMessage, exception?.Message);
    }

    [Fact]
    public void AbandonEnablingTwoFactor_VerificationToken_AsksWithSameAttemptAndToken()
    {
        _twoFactorService.AbandonEnablingTwoFactor(SessionToken, VerificationToken);

        Assert.Equal((_sessionAttempt, VerificationToken), SummarizeAbandonRequest());
    }

    [Fact]
    public void AbandonEnablingTwoFactor_NullVerificationToken_AsksWithEmptyToken()
    {
        _twoFactorService.AbandonEnablingTwoFactor(SessionToken, null);

        Assert.Equal(string.Empty, _twoFactorSettingsService.ReceivedVerificationToken);
    }

    [Fact]
    public void AbandonEnablingTwoFactor_NullSessionToken_DoesNotAskApplication()
    {
        _twoFactorService.AbandonEnablingTwoFactor(null, VerificationToken);

        Assert.Equal(NoCalls, _twoFactorSettingsService.CallCount);
    }

    [Fact]
    public void AbandonEnablingTwoFactor_InvalidSession_ThrowsNothing()
    {
        _twoFactorSettingsService.Failure = new InvalidSessionException();
        Action abandonEnabling = () => _twoFactorService.AbandonEnablingTwoFactor(SessionToken, VerificationToken);

        Exception? exception = Record.Exception(abandonEnabling);

        Assert.Null(exception);
    }

    [Fact]
    public void AbandonEnablingTwoFactor_GuestAccount_ThrowsNothing()
    {
        _twoFactorSettingsService.Failure = new GuestAccountException();
        Action abandonEnabling = () => _twoFactorService.AbandonEnablingTwoFactor(SessionToken, VerificationToken);

        Exception? exception = Record.Exception(abandonEnabling);

        Assert.Null(exception);
    }

    [Fact]
    public void AbandonEnablingTwoFactor_SaveFailure_ThrowsNothing()
    {
        _twoFactorSettingsService.Failure = new DbUpdateException();
        Action abandonEnabling = () => _twoFactorService.AbandonEnablingTwoFactor(SessionToken, VerificationToken);

        Exception? exception = Record.Exception(abandonEnabling);

        Assert.Null(exception);
    }

    [Fact]
    public void AbandonEnablingTwoFactor_DatabaseFailure_ThrowsNothing()
    {
        _twoFactorSettingsService.Failure = new FakeDbException();
        Action abandonEnabling = () => _twoFactorService.AbandonEnablingTwoFactor(SessionToken, VerificationToken);

        Exception? exception = Record.Exception(abandonEnabling);

        Assert.Null(exception);
    }

    [Fact]
    public void StartDisablingTwoFactor_Password_AsksWithSameAttemptAndPassword()
    {
        _twoFactorService.StartDisablingTwoFactor(SessionToken, Password);

        Assert.Equal((_sessionAttempt, Password), SummarizePasswordRequest());
    }

    [Fact]
    public void StartDisablingTwoFactor_NullPassword_AsksWithEmptyPassword()
    {
        _twoFactorService.StartDisablingTwoFactor(SessionToken, null);

        Assert.Equal(string.Empty, _twoFactorSettingsService.ReceivedPassword);
    }

    [Fact]
    public void StartDisablingTwoFactor_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action startDisabling = () => _twoFactorService.StartDisablingTwoFactor(null, Password);

        Assert.Throws<FaultException<InvalidSessionFault>>(startDisabling);
    }

    [Fact]
    public void StartDisablingTwoFactor_InvalidSession_ThrowsInvalidSessionFault()
    {
        _twoFactorSettingsService.Failure = new InvalidSessionException();

        Action startDisabling = () => _twoFactorService.StartDisablingTwoFactor(SessionToken, Password);

        Assert.Throws<FaultException<InvalidSessionFault>>(startDisabling);
    }

    [Fact]
    public void StartDisablingTwoFactor_GuestAccount_ThrowsGuestAccountRejection()
    {
        _twoFactorSettingsService.Failure = new GuestAccountException();

        Action startDisabling = () => _twoFactorService.StartDisablingTwoFactor(SessionToken, Password);

        Assert.Equal(TwoFactorRejectionReason.GuestAccount, RecordRejectionReason(startDisabling));
    }

    [Fact]
    public void StartDisablingTwoFactor_AlreadyDisabled_ThrowsAlreadyDisabledRejection()
    {
        _twoFactorSettingsService.Failure = new TwoFactorRejectedException(TwoFactorRejection.AlreadyDisabled);

        Action startDisabling = () => _twoFactorService.StartDisablingTwoFactor(SessionToken, Password);

        Assert.Equal(TwoFactorRejectionReason.AlreadyDisabled, RecordRejectionReason(startDisabling));
    }

    [Fact]
    public void StartDisablingTwoFactor_AccountRestricted_ThrowsAccountRestrictedFault()
    {
        _twoFactorSettingsService.Failure = new AccountRestrictedException(AccountRestriction.Locked, LockMinutes);

        Action startDisabling = () => _twoFactorService.StartDisablingTwoFactor(SessionToken, Password);

        Assert.Throws<FaultException<AccountRestrictedFault>>(startDisabling);
    }

    [Fact]
    public void StartDisablingTwoFactor_DatabaseFailure_ThrowsUntypedFault()
    {
        _twoFactorSettingsService.Failure = new FakeDbException();

        Action startDisabling = () => _twoFactorService.StartDisablingTwoFactor(SessionToken, Password);

        Assert.Throws<FaultException>(startDisabling);
    }

    [Fact]
    public void StartDisablingTwoFactor_PendingVerification_ReturnsSameVerification()
    {
        _twoFactorSettingsService.PendingVerificationAnswer = _pendingVerification;

        IssuedVerification verification = _twoFactorService.StartDisablingTwoFactor(SessionToken, Password);

        Assert.Equal((VerificationToken, _verificationExpiry), (verification.VerificationToken, verification.ExpiresAt));
    }

    [Fact]
    public void CompleteDisablingTwoFactor_Answer_AsksWithSameAttemptAndAnswer()
    {
        _twoFactorService.CompleteDisablingTwoFactor(SessionToken, _answer);

        Assert.Equal((_sessionAttempt, _verificationAnswer), SummarizeAnswerRequest());
    }

    [Fact]
    public void CompleteDisablingTwoFactor_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action completeDisabling = () => _twoFactorService.CompleteDisablingTwoFactor(null, _answer);

        Assert.Throws<FaultException<InvalidSessionFault>>(completeDisabling);
    }

    [Fact]
    public void CompleteDisablingTwoFactor_NullAnswer_ThrowsInvalidVerificationFault()
    {
        Action completeDisabling = () => _twoFactorService.CompleteDisablingTwoFactor(SessionToken, null);

        Assert.Throws<FaultException<InvalidVerificationFault>>(completeDisabling);
    }

    [Fact]
    public void CompleteDisablingTwoFactor_InvalidSession_ThrowsInvalidSessionFault()
    {
        _twoFactorSettingsService.Failure = new InvalidSessionException();

        Action completeDisabling = () => _twoFactorService.CompleteDisablingTwoFactor(SessionToken, _answer);

        Assert.Throws<FaultException<InvalidSessionFault>>(completeDisabling);
    }

    [Fact]
    public void CompleteDisablingTwoFactor_GuestAccount_ThrowsGuestAccountRejection()
    {
        _twoFactorSettingsService.Failure = new GuestAccountException();

        Action completeDisabling = () => _twoFactorService.CompleteDisablingTwoFactor(SessionToken, _answer);

        Assert.Equal(TwoFactorRejectionReason.GuestAccount, RecordRejectionReason(completeDisabling));
    }

    [Fact]
    public void CompleteDisablingTwoFactor_InvalidVerification_ThrowsInvalidVerificationFault()
    {
        _twoFactorSettingsService.Failure = new InvalidVerificationException();

        Action completeDisabling = () => _twoFactorService.CompleteDisablingTwoFactor(SessionToken, _answer);

        Assert.Throws<FaultException<InvalidVerificationFault>>(completeDisabling);
    }

    [Fact]
    public void CompleteDisablingTwoFactor_WrongCode_ThrowsWrongCodeRejection()
    {
        _twoFactorSettingsService.Failure = new AuthenticatorCodeRejectedException(
            AuthenticatorCodeRejection.WrongCode,
            RemainingAttempts);

        Action completeDisabling = () => _twoFactorService.CompleteDisablingTwoFactor(SessionToken, _answer);

        Assert.Equal(TwoFactorRejectionReason.WrongCode, RecordRejectionReason(completeDisabling));
    }

    [Fact]
    public void CompleteDisablingTwoFactor_AccountRestricted_ThrowsAccountRestrictedFault()
    {
        _twoFactorSettingsService.Failure = new AccountRestrictedException(AccountRestriction.Locked, LockMinutes);

        Action completeDisabling = () => _twoFactorService.CompleteDisablingTwoFactor(SessionToken, _answer);

        Assert.Throws<FaultException<AccountRestrictedFault>>(completeDisabling);
    }

    [Fact]
    public void CompleteDisablingTwoFactor_UnreadableAuthenticatorKey_ThrowsUntypedFault()
    {
        _twoFactorSettingsService.Failure = new CryptographicException();

        Action completeDisabling = () => _twoFactorService.CompleteDisablingTwoFactor(SessionToken, _answer);

        Assert.Throws<FaultException>(completeDisabling);
    }

    [Fact]
    public void CompleteDisablingTwoFactor_DatabaseFailure_ThrowsUntypedFault()
    {
        _twoFactorSettingsService.Failure = new FakeDbException();

        Action completeDisabling = () => _twoFactorService.CompleteDisablingTwoFactor(SessionToken, _answer);

        Assert.Throws<FaultException>(completeDisabling);
    }

    [Fact]
    public void AbandonDisablingTwoFactor_VerificationToken_AsksWithSameAttemptAndToken()
    {
        _twoFactorService.AbandonDisablingTwoFactor(SessionToken, VerificationToken);

        Assert.Equal((_sessionAttempt, VerificationToken), SummarizeAbandonRequest());
    }

    [Fact]
    public void AbandonDisablingTwoFactor_NullVerificationToken_AsksWithEmptyToken()
    {
        _twoFactorService.AbandonDisablingTwoFactor(SessionToken, null);

        Assert.Equal(string.Empty, _twoFactorSettingsService.ReceivedVerificationToken);
    }

    [Fact]
    public void AbandonDisablingTwoFactor_NullSessionToken_DoesNotAskApplication()
    {
        _twoFactorService.AbandonDisablingTwoFactor(null, VerificationToken);

        Assert.Equal(NoCalls, _twoFactorSettingsService.CallCount);
    }

    [Fact]
    public void AbandonDisablingTwoFactor_InvalidSession_ThrowsNothing()
    {
        _twoFactorSettingsService.Failure = new InvalidSessionException();
        Action abandonDisabling = () => _twoFactorService.AbandonDisablingTwoFactor(SessionToken, VerificationToken);

        Exception? exception = Record.Exception(abandonDisabling);

        Assert.Null(exception);
    }

    [Fact]
    public void AbandonDisablingTwoFactor_GuestAccount_ThrowsNothing()
    {
        _twoFactorSettingsService.Failure = new GuestAccountException();
        Action abandonDisabling = () => _twoFactorService.AbandonDisablingTwoFactor(SessionToken, VerificationToken);

        Exception? exception = Record.Exception(abandonDisabling);

        Assert.Null(exception);
    }

    [Fact]
    public void AbandonDisablingTwoFactor_DatabaseFailure_ThrowsNothing()
    {
        _twoFactorSettingsService.Failure = new FakeDbException();
        Action abandonDisabling = () => _twoFactorService.AbandonDisablingTwoFactor(SessionToken, VerificationToken);

        Exception? exception = Record.Exception(abandonDisabling);

        Assert.Null(exception);
    }

    private static TwoFactorRejectionReason? RecordRejectionReason(Action operation)
    {
        Exception? exception = Record.Exception(operation);
        var rejection = exception as FaultException<TwoFactorRejectedFault>;
        return rejection?.Detail.Reason;
    }

    private static (string?, string?, string?, DateTime) SummarizeSetup(TwoFactorSetup setup)
    {
        return (setup.SetupUri, setup.ManualEntryKey, setup.VerificationToken, setup.ExpiresAt);
    }

    private (string, DateTime) SummarizeEnabledQuery()
    {
        return (_twoFactorSettingsService.ReceivedSessionToken, _twoFactorSettingsService.ReceivedNow);
    }

    private (SessionAttempt, string) SummarizePasswordRequest()
    {
        return (_twoFactorSettingsService.ReceivedAttempt, _twoFactorSettingsService.ReceivedPassword);
    }

    private (SessionAttempt, VerificationAnswer) SummarizeAnswerRequest()
    {
        return (_twoFactorSettingsService.ReceivedAttempt, _twoFactorSettingsService.ReceivedAnswer);
    }

    private (SessionAttempt, string) SummarizeAbandonRequest()
    {
        return (_twoFactorSettingsService.ReceivedAttempt, _twoFactorSettingsService.ReceivedVerificationToken);
    }
}
