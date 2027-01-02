using System;
using System.Security.Cryptography;
using Bastion.Contracts.Accounts;
using Bastion.Contracts.Accounts.TwoFactor;
using Bastion.Contracts.Sessions;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Accounts.TwoFactor;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Accounts;
using Bastion.Server.Host.Tests.Fakes;
using CoreWCF;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;
using ContractEmailCodeNotSentReason = Bastion.Contracts.Accounts.EmailCodeNotSentReason;
using DomainEmailCodeNotSentReason = Bastion.Server.Application.Accounts.TwoFactor.EmailCodeNotSentReason;

namespace Bastion.Server.Host.Tests.Accounts;

public sealed class TestTwoFactorService
{
    private const string SessionToken = "open-session-token";
    private const string Password = "Secret#2026";
    private const string CallerAddressOutsideCall = "0.0.0.0";
    private const string VerificationToken = "verification-token";
    private const string AuthenticatorCode = "123456";
    private const string EmailCode = "482913";
    private const string SetupUri = "otpauth://totp/Bastion:luis_quo?secret=JBSWY3DPEHPK3PXP";
    private const string ManualEntryKey = "JBSWY3DPEHPK3PXP";
    private const int LockMinutes = 15;
    private const int RemainingAttempts = 2;
    private const int RetryAfterSeconds = 37;
    private const int TwoTries = 2;
    private const TwoFactorRejection UnknownRejection = (TwoFactorRejection)99;
    private const TwoFactorCodeRejection UnknownCodeRejection = (TwoFactorCodeRejection)99;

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

    private static readonly EmailCodeAnswer _emailAnswer = new()
    {
        VerificationToken = VerificationToken,
        EmailCode = EmailCode,
    };

    private static readonly PendingVerification _noVerification = new(string.Empty, DateTime.MinValue);

    private readonly ITwoFactorSettingsService _twoFactorSettingsService = Substitute.For<ITwoFactorSettingsService>();
    private readonly TwoFactorService _twoFactorService;

    public TestTwoFactorService()
    {
        var noSetup = new AuthenticatorSetup(string.Empty, string.Empty, _noVerification);
        _twoFactorSettingsService.StartEnablingTwoFactor(default!, default!).ReturnsForAnyArgs(noSetup);
        _twoFactorSettingsService.StartDisablingTwoFactor(default!, default!).ReturnsForAnyArgs(_noVerification);
        var clock = new FixedTimeProvider(_now);
        var changeRetry = new ConcurrentChangeRetry(Substitute.For<IUnitOfWork>());
        _twoFactorService = new TwoFactorService(_twoFactorSettingsService, changeRetry, clock);
    }

    public static TheoryData<TwoFactorRejection, TwoFactorRejectionReason> Rejections => new()
    {
        { TwoFactorRejection.WrongPassword, TwoFactorRejectionReason.WrongPassword },
        { TwoFactorRejection.AlreadyEnabled, TwoFactorRejectionReason.AlreadyEnabled },
        { TwoFactorRejection.AlreadyDisabled, TwoFactorRejectionReason.AlreadyDisabled },
    };

    public static TheoryData<TwoFactorCodeRejection, TwoFactorRejectionReason> CodeRejections => new()
    {
        { TwoFactorCodeRejection.WrongCode, TwoFactorRejectionReason.WrongCode },
        { TwoFactorCodeRejection.AttemptsExhausted, TwoFactorRejectionReason.AttemptsExhausted },
        { TwoFactorCodeRejection.CodeAlreadyUsed, TwoFactorRejectionReason.CodeAlreadyUsed },
    };

    public static TheoryData<DomainEmailCodeNotSentReason, ContractEmailCodeNotSentReason> NotSentReasons => new()
    {
        { DomainEmailCodeNotSentReason.TooSoon, ContractEmailCodeNotSentReason.TooSoon },
        { DomainEmailCodeNotSentReason.DeliveryFailed, ContractEmailCodeNotSentReason.DeliveryFailed },
    };

    [Fact]
    public void IsTwoFactorEnabled_SessionToken_AsksWithSameTokenAndClockTime()
    {
        _twoFactorService.IsTwoFactorEnabled(SessionToken);

        _twoFactorSettingsService.Received(1).IsTwoFactorEnabled(SessionToken, _now);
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
        _twoFactorSettingsService.IsTwoFactorEnabled(default!, default).ThrowsForAnyArgs(new InvalidSessionException());

        Action isTwoFactorEnabled = () => _twoFactorService.IsTwoFactorEnabled(SessionToken);

        Assert.Throws<FaultException<InvalidSessionFault>>(isTwoFactorEnabled);
    }

    [Fact]
    public void IsTwoFactorEnabled_GuestAccount_ThrowsGuestAccountRejection()
    {
        _twoFactorSettingsService.IsTwoFactorEnabled(default!, default).ThrowsForAnyArgs(new GuestAccountException());

        Action isTwoFactorEnabled = () => _twoFactorService.IsTwoFactorEnabled(SessionToken);

        Assert.Equal(TwoFactorRejectionReason.GuestAccount, RecordRejectionReason(isTwoFactorEnabled));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IsTwoFactorEnabled_ApplicationAnswer_ReturnsSameAnswer(bool isEnabled)
    {
        _twoFactorSettingsService.IsTwoFactorEnabled(default!, default).ReturnsForAnyArgs(isEnabled);

        bool isTwoFactorEnabled = _twoFactorService.IsTwoFactorEnabled(SessionToken);

        Assert.Equal(isEnabled, isTwoFactorEnabled);
    }

    [Fact]
    public void StartEnablingTwoFactor_Password_AsksWithSameAttemptAndPassword()
    {
        _twoFactorService.StartEnablingTwoFactor(SessionToken, Password);

        _twoFactorSettingsService.Received(1).StartEnablingTwoFactor(_sessionAttempt, Password);
    }

    [Fact]
    public void StartEnablingTwoFactor_NullPassword_AsksWithEmptyPassword()
    {
        _twoFactorService.StartEnablingTwoFactor(SessionToken, null);

        _twoFactorSettingsService.Received(1).StartEnablingTwoFactor(Arg.Any<SessionAttempt>(), string.Empty);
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
        _twoFactorSettingsService.StartEnablingTwoFactor(default!, default!)
            .ThrowsForAnyArgs(new InvalidSessionException());

        Action startEnabling = () => _twoFactorService.StartEnablingTwoFactor(SessionToken, Password);

        Assert.Throws<FaultException<InvalidSessionFault>>(startEnabling);
    }

    [Fact]
    public void StartEnablingTwoFactor_GuestAccount_ThrowsGuestAccountRejection()
    {
        _twoFactorSettingsService.StartEnablingTwoFactor(default!, default!)
            .ThrowsForAnyArgs(new GuestAccountException());

        Action startEnabling = () => _twoFactorService.StartEnablingTwoFactor(SessionToken, Password);

        Assert.Equal(TwoFactorRejectionReason.GuestAccount, RecordRejectionReason(startEnabling));
    }

    [Theory]
    [MemberData(nameof(Rejections))]
    public void StartEnablingTwoFactor_Rejected_ThrowsSameRejection(
        TwoFactorRejection rejection,
        TwoFactorRejectionReason expectedReason)
    {
        _twoFactorSettingsService.StartEnablingTwoFactor(default!, default!)
            .ThrowsForAnyArgs(new TwoFactorRejectedException(rejection));

        Action startEnabling = () => _twoFactorService.StartEnablingTwoFactor(SessionToken, Password);

        Assert.Equal(expectedReason, RecordRejectionReason(startEnabling));
    }

    [Fact]
    public void StartEnablingTwoFactor_UnknownRejection_ThrowsArgumentOutOfRangeException()
    {
        _twoFactorSettingsService.StartEnablingTwoFactor(default!, default!)
            .ThrowsForAnyArgs(new TwoFactorRejectedException(UnknownRejection));

        Action startEnabling = () => _twoFactorService.StartEnablingTwoFactor(SessionToken, Password);

        Assert.Throws<ArgumentOutOfRangeException>(startEnabling);
    }

    [Fact]
    public void StartEnablingTwoFactor_AccountRestricted_ThrowsAccountRestrictedFault()
    {
        _twoFactorSettingsService.StartEnablingTwoFactor(default!, default!)
            .ThrowsForAnyArgs(new AccountRestrictedException(AccountRestriction.Locked, LockMinutes));

        Action startEnabling = () => _twoFactorService.StartEnablingTwoFactor(SessionToken, Password);

        Assert.Throws<FaultException<AccountRestrictedFault>>(startEnabling);
    }

    [Fact]
    public void StartEnablingTwoFactor_AuthenticatorSetup_ReturnsSameSetup()
    {
        var authenticatorSetup = new AuthenticatorSetup(SetupUri, ManualEntryKey, _pendingVerification);
        _twoFactorSettingsService.StartEnablingTwoFactor(default!, default!).ReturnsForAnyArgs(authenticatorSetup);

        TwoFactorSetup setup = _twoFactorService.StartEnablingTwoFactor(SessionToken, Password);

        Assert.Equal((SetupUri, ManualEntryKey, VerificationToken, _verificationExpiry), SummarizeSetup(setup));
    }

    [Fact]
    public void CompleteEnablingTwoFactor_Answer_AsksWithSameAttemptAndAnswer()
    {
        _twoFactorService.CompleteEnablingTwoFactor(SessionToken, _answer);

        _twoFactorSettingsService.Received(1).CompleteEnablingTwoFactor(_sessionAttempt, _verificationAnswer);
    }

    [Fact]
    public void CompleteEnablingTwoFactor_AnswerWithoutValues_AsksWithEmptyValues()
    {
        var answer = new AuthenticatorAnswer();
        var expectedAnswer = new VerificationAnswer(string.Empty, string.Empty);

        _twoFactorService.CompleteEnablingTwoFactor(SessionToken, answer);

        _twoFactorSettingsService.Received(1).CompleteEnablingTwoFactor(Arg.Any<SessionAttempt>(), expectedAnswer);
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
        _twoFactorSettingsService
            .WhenForAnyArgs(service => service.CompleteEnablingTwoFactor(default!, default!))
            .Throw(new InvalidSessionException());

        Action completeEnabling = () => _twoFactorService.CompleteEnablingTwoFactor(SessionToken, _answer);

        Assert.Throws<FaultException<InvalidSessionFault>>(completeEnabling);
    }

    [Fact]
    public void CompleteEnablingTwoFactor_GuestAccount_ThrowsGuestAccountRejection()
    {
        _twoFactorSettingsService
            .WhenForAnyArgs(service => service.CompleteEnablingTwoFactor(default!, default!))
            .Throw(new GuestAccountException());

        Action completeEnabling = () => _twoFactorService.CompleteEnablingTwoFactor(SessionToken, _answer);

        Assert.Equal(TwoFactorRejectionReason.GuestAccount, RecordRejectionReason(completeEnabling));
    }

    [Fact]
    public void CompleteEnablingTwoFactor_InvalidVerification_ThrowsInvalidVerificationFault()
    {
        _twoFactorSettingsService
            .WhenForAnyArgs(service => service.CompleteEnablingTwoFactor(default!, default!))
            .Throw(new InvalidVerificationException());

        Action completeEnabling = () => _twoFactorService.CompleteEnablingTwoFactor(SessionToken, _answer);

        Assert.Throws<FaultException<InvalidVerificationFault>>(completeEnabling);
    }

    [Theory]
    [MemberData(nameof(CodeRejections))]
    public void CompleteEnablingTwoFactor_CodeRejected_ThrowsSameRejectionAndRemainingAttempts(
        TwoFactorCodeRejection rejection,
        TwoFactorRejectionReason expectedReason)
    {
        _twoFactorSettingsService
            .WhenForAnyArgs(service => service.CompleteEnablingTwoFactor(default!, default!))
            .Throw(new TwoFactorCodeRejectedException(rejection, RemainingAttempts));
        Action completeEnabling = () => _twoFactorService.CompleteEnablingTwoFactor(SessionToken, _answer);

        Exception? exception = Record.Exception(completeEnabling);

        var fault = exception as FaultException<TwoFactorRejectedFault>;
        Assert.Equal((expectedReason, RemainingAttempts), (fault?.Detail.Reason, fault?.Detail.RemainingAttempts));
    }

    [Fact]
    public void CompleteEnablingTwoFactor_UnknownCodeRejection_ThrowsArgumentOutOfRangeException()
    {
        _twoFactorSettingsService
            .WhenForAnyArgs(service => service.CompleteEnablingTwoFactor(default!, default!))
            .Throw(new TwoFactorCodeRejectedException(UnknownCodeRejection, RemainingAttempts));

        Action completeEnabling = () => _twoFactorService.CompleteEnablingTwoFactor(SessionToken, _answer);

        Assert.Throws<ArgumentOutOfRangeException>(completeEnabling);
    }

    [Fact]
    public void CompleteEnablingTwoFactor_AccountRestricted_ThrowsAccountRestrictedFault()
    {
        _twoFactorSettingsService
            .WhenForAnyArgs(service => service.CompleteEnablingTwoFactor(default!, default!))
            .Throw(new AccountRestrictedException(AccountRestriction.Locked, LockMinutes));

        Action completeEnabling = () => _twoFactorService.CompleteEnablingTwoFactor(SessionToken, _answer);

        Assert.Throws<FaultException<AccountRestrictedFault>>(completeEnabling);
    }

    [Fact]
    public void CompleteEnablingTwoFactor_UnreadableAuthenticatorKey_ThrowsUntypedFault()
    {
        _twoFactorSettingsService
            .WhenForAnyArgs(service => service.CompleteEnablingTwoFactor(default!, default!))
            .Throw(new CryptographicException());

        Action completeEnabling = () => _twoFactorService.CompleteEnablingTwoFactor(SessionToken, _answer);

        Assert.Throws<FaultException>(completeEnabling);
    }

    [Fact]
    public void AbandonEnablingTwoFactor_VerificationToken_AsksWithSameAttemptAndToken()
    {
        _twoFactorService.AbandonEnablingTwoFactor(SessionToken, VerificationToken);

        _twoFactorSettingsService.Received(1).AbandonEnablingTwoFactor(_sessionAttempt, VerificationToken);
    }

    [Fact]
    public void AbandonEnablingTwoFactor_NullVerificationToken_AsksWithEmptyToken()
    {
        _twoFactorService.AbandonEnablingTwoFactor(SessionToken, null);

        _twoFactorSettingsService.Received(1).AbandonEnablingTwoFactor(Arg.Any<SessionAttempt>(), string.Empty);
    }

    [Fact]
    public void AbandonEnablingTwoFactor_NullSessionToken_DoesNotAskApplication()
    {
        _twoFactorService.AbandonEnablingTwoFactor(null, VerificationToken);

        Assert.Empty(_twoFactorSettingsService.ReceivedCalls());
    }

    [Fact]
    public void AbandonEnablingTwoFactor_InvalidSession_ThrowsNothing()
    {
        _twoFactorSettingsService
            .WhenForAnyArgs(service => service.AbandonEnablingTwoFactor(default!, default!))
            .Throw(new InvalidSessionException());
        Action abandonEnabling = () => _twoFactorService.AbandonEnablingTwoFactor(SessionToken, VerificationToken);

        Exception? exception = Record.Exception(abandonEnabling);

        Assert.Null(exception);
    }

    [Fact]
    public void AbandonEnablingTwoFactor_GuestAccount_ThrowsNothing()
    {
        _twoFactorSettingsService
            .WhenForAnyArgs(service => service.AbandonEnablingTwoFactor(default!, default!))
            .Throw(new GuestAccountException());
        Action abandonEnabling = () => _twoFactorService.AbandonEnablingTwoFactor(SessionToken, VerificationToken);

        Exception? exception = Record.Exception(abandonEnabling);

        Assert.Null(exception);
    }

    [Fact]
    public void StartDisablingTwoFactor_Password_AsksWithSameAttemptAndPassword()
    {
        _twoFactorService.StartDisablingTwoFactor(SessionToken, Password);

        _twoFactorSettingsService.Received(1).StartDisablingTwoFactor(_sessionAttempt, Password);
    }

    [Fact]
    public void StartDisablingTwoFactor_NullPassword_AsksWithEmptyPassword()
    {
        _twoFactorService.StartDisablingTwoFactor(SessionToken, null);

        _twoFactorSettingsService.Received(1).StartDisablingTwoFactor(Arg.Any<SessionAttempt>(), string.Empty);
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
        _twoFactorSettingsService.StartDisablingTwoFactor(default!, default!)
            .ThrowsForAnyArgs(new InvalidSessionException());

        Action startDisabling = () => _twoFactorService.StartDisablingTwoFactor(SessionToken, Password);

        Assert.Throws<FaultException<InvalidSessionFault>>(startDisabling);
    }

    [Fact]
    public void StartDisablingTwoFactor_GuestAccount_ThrowsGuestAccountRejection()
    {
        _twoFactorSettingsService.StartDisablingTwoFactor(default!, default!)
            .ThrowsForAnyArgs(new GuestAccountException());

        Action startDisabling = () => _twoFactorService.StartDisablingTwoFactor(SessionToken, Password);

        Assert.Equal(TwoFactorRejectionReason.GuestAccount, RecordRejectionReason(startDisabling));
    }

    [Fact]
    public void StartDisablingTwoFactor_AlreadyDisabled_ThrowsAlreadyDisabledRejection()
    {
        _twoFactorSettingsService.StartDisablingTwoFactor(default!, default!)
            .ThrowsForAnyArgs(new TwoFactorRejectedException(TwoFactorRejection.AlreadyDisabled));

        Action startDisabling = () => _twoFactorService.StartDisablingTwoFactor(SessionToken, Password);

        Assert.Equal(TwoFactorRejectionReason.AlreadyDisabled, RecordRejectionReason(startDisabling));
    }

    [Fact]
    public void StartDisablingTwoFactor_AccountRestricted_ThrowsAccountRestrictedFault()
    {
        _twoFactorSettingsService.StartDisablingTwoFactor(default!, default!)
            .ThrowsForAnyArgs(new AccountRestrictedException(AccountRestriction.Locked, LockMinutes));

        Action startDisabling = () => _twoFactorService.StartDisablingTwoFactor(SessionToken, Password);

        Assert.Throws<FaultException<AccountRestrictedFault>>(startDisabling);
    }

    [Fact]
    public void StartDisablingTwoFactor_PendingVerification_ReturnsSameVerification()
    {
        _twoFactorSettingsService.StartDisablingTwoFactor(default!, default!).ReturnsForAnyArgs(_pendingVerification);

        IssuedVerification verification = _twoFactorService.StartDisablingTwoFactor(SessionToken, Password);

        Assert.Equal((VerificationToken, _verificationExpiry), (verification.VerificationToken, verification.ExpiresAt));
    }

    [Fact]
    public void CompleteDisablingTwoFactor_Answer_AsksWithSameAttemptAndAnswer()
    {
        _twoFactorService.CompleteDisablingTwoFactor(SessionToken, _answer);

        _twoFactorSettingsService.Received(1).CompleteDisablingTwoFactor(_sessionAttempt, _verificationAnswer);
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
        _twoFactorSettingsService
            .WhenForAnyArgs(service => service.CompleteDisablingTwoFactor(default!, default!))
            .Throw(new InvalidSessionException());

        Action completeDisabling = () => _twoFactorService.CompleteDisablingTwoFactor(SessionToken, _answer);

        Assert.Throws<FaultException<InvalidSessionFault>>(completeDisabling);
    }

    [Fact]
    public void CompleteDisablingTwoFactor_GuestAccount_ThrowsGuestAccountRejection()
    {
        _twoFactorSettingsService
            .WhenForAnyArgs(service => service.CompleteDisablingTwoFactor(default!, default!))
            .Throw(new GuestAccountException());

        Action completeDisabling = () => _twoFactorService.CompleteDisablingTwoFactor(SessionToken, _answer);

        Assert.Equal(TwoFactorRejectionReason.GuestAccount, RecordRejectionReason(completeDisabling));
    }

    [Fact]
    public void CompleteDisablingTwoFactor_InvalidVerification_ThrowsInvalidVerificationFault()
    {
        _twoFactorSettingsService
            .WhenForAnyArgs(service => service.CompleteDisablingTwoFactor(default!, default!))
            .Throw(new InvalidVerificationException());

        Action completeDisabling = () => _twoFactorService.CompleteDisablingTwoFactor(SessionToken, _answer);

        Assert.Throws<FaultException<InvalidVerificationFault>>(completeDisabling);
    }

    [Fact]
    public void CompleteDisablingTwoFactor_WrongCode_ThrowsWrongCodeRejection()
    {
        _twoFactorSettingsService
            .WhenForAnyArgs(service => service.CompleteDisablingTwoFactor(default!, default!))
            .Throw(new TwoFactorCodeRejectedException(TwoFactorCodeRejection.WrongCode, RemainingAttempts));

        Action completeDisabling = () => _twoFactorService.CompleteDisablingTwoFactor(SessionToken, _answer);

        Assert.Equal(TwoFactorRejectionReason.WrongCode, RecordRejectionReason(completeDisabling));
    }

    [Fact]
    public void CompleteDisablingTwoFactor_AccountRestricted_ThrowsAccountRestrictedFault()
    {
        _twoFactorSettingsService
            .WhenForAnyArgs(service => service.CompleteDisablingTwoFactor(default!, default!))
            .Throw(new AccountRestrictedException(AccountRestriction.Locked, LockMinutes));

        Action completeDisabling = () => _twoFactorService.CompleteDisablingTwoFactor(SessionToken, _answer);

        Assert.Throws<FaultException<AccountRestrictedFault>>(completeDisabling);
    }

    [Fact]
    public void CompleteDisablingTwoFactor_UnreadableAuthenticatorKey_ThrowsUntypedFault()
    {
        _twoFactorSettingsService
            .WhenForAnyArgs(service => service.CompleteDisablingTwoFactor(default!, default!))
            .Throw(new CryptographicException());

        Action completeDisabling = () => _twoFactorService.CompleteDisablingTwoFactor(SessionToken, _answer);

        Assert.Throws<FaultException>(completeDisabling);
    }

    [Fact]
    public void CompleteDisablingTwoFactor_ConcurrentChange_TriesOnceMore()
    {
        _twoFactorSettingsService
            .WhenForAnyArgs(service => service.CompleteDisablingTwoFactor(default!, default!))
            .Do(Callback.FirstThrow(new ConcurrentChangeException()));

        _twoFactorService.CompleteDisablingTwoFactor(SessionToken, _answer);

        _twoFactorSettingsService.ReceivedWithAnyArgs(TwoTries).CompleteDisablingTwoFactor(default!, default!);
    }

    [Fact]
    public void CompleteDisablingTwoFactor_TwoConcurrentChanges_ThrowsUntypedFault()
    {
        _twoFactorSettingsService
            .WhenForAnyArgs(service => service.CompleteDisablingTwoFactor(default!, default!))
            .Throw(new ConcurrentChangeException());

        Action completeDisabling = () => _twoFactorService.CompleteDisablingTwoFactor(SessionToken, _answer);

        Assert.Throws<FaultException>(completeDisabling);
    }

    [Fact]
    public void CompleteDisablingTwoFactor_DatabaseFailure_LeavesFailureToFaultHandler()
    {
        _twoFactorSettingsService
            .WhenForAnyArgs(service => service.CompleteDisablingTwoFactor(default!, default!))
            .Throw(new FakeDbException());

        Action completeDisabling = () => _twoFactorService.CompleteDisablingTwoFactor(SessionToken, _answer);

        Assert.Throws<FakeDbException>(completeDisabling);
    }

    [Fact]
    public void SendRemovalEmailCode_VerificationToken_AsksWithSameAttemptAndToken()
    {
        _twoFactorService.SendRemovalEmailCode(SessionToken, VerificationToken);

        _twoFactorSettingsService.Received(1).SendRemovalEmailCode(_sessionAttempt, VerificationToken);
    }

    [Fact]
    public void SendRemovalEmailCode_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action sendRemovalEmailCode = () => _twoFactorService.SendRemovalEmailCode(null, VerificationToken);

        Assert.Throws<FaultException<InvalidSessionFault>>(sendRemovalEmailCode);
    }

    [Fact]
    public void SendRemovalEmailCode_NullVerificationToken_ThrowsInvalidVerificationFault()
    {
        Action sendRemovalEmailCode = () => _twoFactorService.SendRemovalEmailCode(SessionToken, null);

        Assert.Throws<FaultException<InvalidVerificationFault>>(sendRemovalEmailCode);
    }

    [Fact]
    public void SendRemovalEmailCode_InvalidSession_ThrowsInvalidSessionFault()
    {
        _twoFactorSettingsService
            .WhenForAnyArgs(service => service.SendRemovalEmailCode(default!, default!))
            .Throw(new InvalidSessionException());

        Action sendRemovalEmailCode = () => _twoFactorService.SendRemovalEmailCode(SessionToken, VerificationToken);

        Assert.Throws<FaultException<InvalidSessionFault>>(sendRemovalEmailCode);
    }

    [Fact]
    public void SendRemovalEmailCode_GuestAccount_ThrowsGuestAccountRejection()
    {
        _twoFactorSettingsService
            .WhenForAnyArgs(service => service.SendRemovalEmailCode(default!, default!))
            .Throw(new GuestAccountException());

        Action sendRemovalEmailCode = () => _twoFactorService.SendRemovalEmailCode(SessionToken, VerificationToken);

        Assert.Equal(TwoFactorRejectionReason.GuestAccount, RecordRejectionReason(sendRemovalEmailCode));
    }

    [Fact]
    public void SendRemovalEmailCode_InvalidVerification_ThrowsInvalidVerificationFault()
    {
        _twoFactorSettingsService
            .WhenForAnyArgs(service => service.SendRemovalEmailCode(default!, default!))
            .Throw(new InvalidVerificationException());

        Action sendRemovalEmailCode = () => _twoFactorService.SendRemovalEmailCode(SessionToken, VerificationToken);

        Assert.Throws<FaultException<InvalidVerificationFault>>(sendRemovalEmailCode);
    }

    [Fact]
    public void SendRemovalEmailCode_AccountRestricted_ThrowsAccountRestrictedFault()
    {
        _twoFactorSettingsService
            .WhenForAnyArgs(service => service.SendRemovalEmailCode(default!, default!))
            .Throw(new AccountRestrictedException(AccountRestriction.Locked, LockMinutes));

        Action sendRemovalEmailCode = () => _twoFactorService.SendRemovalEmailCode(SessionToken, VerificationToken);

        Assert.Throws<FaultException<AccountRestrictedFault>>(sendRemovalEmailCode);
    }

    [Theory]
    [MemberData(nameof(NotSentReasons))]
    public void SendRemovalEmailCode_EmailCodeNotSent_ThrowsSameReasonAndRetrySeconds(
        DomainEmailCodeNotSentReason reason,
        ContractEmailCodeNotSentReason expectedReason)
    {
        _twoFactorSettingsService
            .WhenForAnyArgs(service => service.SendRemovalEmailCode(default!, default!))
            .Throw(new EmailCodeNotSentException(reason, RetryAfterSeconds));
        Action sendRemovalEmailCode = () => _twoFactorService.SendRemovalEmailCode(SessionToken, VerificationToken);

        Exception? exception = Record.Exception(sendRemovalEmailCode);

        var fault = exception as FaultException<EmailCodeNotSentFault>;
        Assert.Equal((expectedReason, RetryAfterSeconds), (fault?.Detail.Reason, fault?.Detail.RetryAfterSeconds));
    }

    [Fact]
    public void SendRemovalEmailCode_DatabaseFailure_LeavesFailureToFaultHandler()
    {
        _twoFactorSettingsService
            .WhenForAnyArgs(service => service.SendRemovalEmailCode(default!, default!))
            .Throw(new FakeDbException());

        Action sendRemovalEmailCode = () => _twoFactorService.SendRemovalEmailCode(SessionToken, VerificationToken);

        Assert.Throws<FakeDbException>(sendRemovalEmailCode);
    }

    [Fact]
    public void CompleteDisablingWithEmailCode_Answer_AsksWithSameAttemptAndAnswer()
    {
        var expectedAnswer = new VerificationAnswer(VerificationToken, EmailCode);

        _twoFactorService.CompleteDisablingWithEmailCode(SessionToken, _emailAnswer);

        _twoFactorSettingsService.Received(1).CompleteDisablingWithEmailCode(_sessionAttempt, expectedAnswer);
    }

    [Fact]
    public void CompleteDisablingWithEmailCode_AnswerWithoutValues_AsksWithEmptyValues()
    {
        var answer = new EmailCodeAnswer();
        var expectedAnswer = new VerificationAnswer(string.Empty, string.Empty);

        _twoFactorService.CompleteDisablingWithEmailCode(SessionToken, answer);

        _twoFactorSettingsService.Received(1).CompleteDisablingWithEmailCode(Arg.Any<SessionAttempt>(), expectedAnswer);
    }

    [Fact]
    public void CompleteDisablingWithEmailCode_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action completeDisabling = () => _twoFactorService.CompleteDisablingWithEmailCode(null, _emailAnswer);

        Assert.Throws<FaultException<InvalidSessionFault>>(completeDisabling);
    }

    [Fact]
    public void CompleteDisablingWithEmailCode_NullAnswer_ThrowsInvalidVerificationFault()
    {
        Action completeDisabling = () => _twoFactorService.CompleteDisablingWithEmailCode(SessionToken, null);

        Assert.Throws<FaultException<InvalidVerificationFault>>(completeDisabling);
    }

    [Fact]
    public void CompleteDisablingWithEmailCode_InvalidSession_ThrowsInvalidSessionFault()
    {
        _twoFactorSettingsService
            .WhenForAnyArgs(service => service.CompleteDisablingWithEmailCode(default!, default!))
            .Throw(new InvalidSessionException());

        Action completeDisabling = () => _twoFactorService.CompleteDisablingWithEmailCode(SessionToken, _emailAnswer);

        Assert.Throws<FaultException<InvalidSessionFault>>(completeDisabling);
    }

    [Fact]
    public void CompleteDisablingWithEmailCode_GuestAccount_ThrowsGuestAccountRejection()
    {
        _twoFactorSettingsService
            .WhenForAnyArgs(service => service.CompleteDisablingWithEmailCode(default!, default!))
            .Throw(new GuestAccountException());

        Action completeDisabling = () => _twoFactorService.CompleteDisablingWithEmailCode(SessionToken, _emailAnswer);

        Assert.Equal(TwoFactorRejectionReason.GuestAccount, RecordRejectionReason(completeDisabling));
    }

    [Fact]
    public void CompleteDisablingWithEmailCode_InvalidVerification_ThrowsInvalidVerificationFault()
    {
        _twoFactorSettingsService
            .WhenForAnyArgs(service => service.CompleteDisablingWithEmailCode(default!, default!))
            .Throw(new InvalidVerificationException());

        Action completeDisabling = () => _twoFactorService.CompleteDisablingWithEmailCode(SessionToken, _emailAnswer);

        Assert.Throws<FaultException<InvalidVerificationFault>>(completeDisabling);
    }

    [Theory]
    [MemberData(nameof(CodeRejections))]
    public void CompleteDisablingWithEmailCode_CodeRejected_ThrowsSameRejectionAndRemainingAttempts(
        TwoFactorCodeRejection rejection,
        TwoFactorRejectionReason expectedReason)
    {
        _twoFactorSettingsService
            .WhenForAnyArgs(service => service.CompleteDisablingWithEmailCode(default!, default!))
            .Throw(new TwoFactorCodeRejectedException(rejection, RemainingAttempts));
        Action completeDisabling = () => _twoFactorService.CompleteDisablingWithEmailCode(SessionToken, _emailAnswer);

        Exception? exception = Record.Exception(completeDisabling);

        var fault = exception as FaultException<TwoFactorRejectedFault>;
        Assert.Equal((expectedReason, RemainingAttempts), (fault?.Detail.Reason, fault?.Detail.RemainingAttempts));
    }

    [Fact]
    public void CompleteDisablingWithEmailCode_AccountRestricted_ThrowsAccountRestrictedFault()
    {
        _twoFactorSettingsService
            .WhenForAnyArgs(service => service.CompleteDisablingWithEmailCode(default!, default!))
            .Throw(new AccountRestrictedException(AccountRestriction.Locked, LockMinutes));

        Action completeDisabling = () => _twoFactorService.CompleteDisablingWithEmailCode(SessionToken, _emailAnswer);

        Assert.Throws<FaultException<AccountRestrictedFault>>(completeDisabling);
    }

    [Fact]
    public void CompleteDisablingWithEmailCode_DatabaseFailure_LeavesFailureToFaultHandler()
    {
        _twoFactorSettingsService
            .WhenForAnyArgs(service => service.CompleteDisablingWithEmailCode(default!, default!))
            .Throw(new FakeDbException());

        Action completeDisabling = () => _twoFactorService.CompleteDisablingWithEmailCode(SessionToken, _emailAnswer);

        Assert.Throws<FakeDbException>(completeDisabling);
    }

    [Fact]
    public void AbandonDisablingTwoFactor_VerificationToken_AsksWithSameAttemptAndToken()
    {
        _twoFactorService.AbandonDisablingTwoFactor(SessionToken, VerificationToken);

        _twoFactorSettingsService.Received(1).AbandonDisablingTwoFactor(_sessionAttempt, VerificationToken);
    }

    [Fact]
    public void AbandonDisablingTwoFactor_TwoConcurrentChanges_TriesTwiceWithoutFailing()
    {
        _twoFactorSettingsService
            .WhenForAnyArgs(service => service.AbandonDisablingTwoFactor(default!, default!))
            .Throw(new ConcurrentChangeException());

        _twoFactorService.AbandonDisablingTwoFactor(SessionToken, VerificationToken);

        _twoFactorSettingsService.ReceivedWithAnyArgs(TwoTries).AbandonDisablingTwoFactor(default!, default!);
    }

    [Fact]
    public void AbandonDisablingTwoFactor_NullVerificationToken_AsksWithEmptyToken()
    {
        _twoFactorService.AbandonDisablingTwoFactor(SessionToken, null);

        _twoFactorSettingsService.Received(1).AbandonDisablingTwoFactor(Arg.Any<SessionAttempt>(), string.Empty);
    }

    [Fact]
    public void AbandonDisablingTwoFactor_NullSessionToken_DoesNotAskApplication()
    {
        _twoFactorService.AbandonDisablingTwoFactor(null, VerificationToken);

        Assert.Empty(_twoFactorSettingsService.ReceivedCalls());
    }

    [Fact]
    public void AbandonDisablingTwoFactor_InvalidSession_ThrowsNothing()
    {
        _twoFactorSettingsService
            .WhenForAnyArgs(service => service.AbandonDisablingTwoFactor(default!, default!))
            .Throw(new InvalidSessionException());
        Action abandonDisabling = () => _twoFactorService.AbandonDisablingTwoFactor(SessionToken, VerificationToken);

        Exception? exception = Record.Exception(abandonDisabling);

        Assert.Null(exception);
    }

    [Fact]
    public void AbandonDisablingTwoFactor_GuestAccount_ThrowsNothing()
    {
        _twoFactorSettingsService
            .WhenForAnyArgs(service => service.AbandonDisablingTwoFactor(default!, default!))
            .Throw(new GuestAccountException());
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
}
