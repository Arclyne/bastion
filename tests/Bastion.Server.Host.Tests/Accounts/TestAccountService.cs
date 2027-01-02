using System;
using System.Security.Cryptography;
using Bastion.Contracts.Accounts;
using Bastion.Contracts.Accounts.Login;
using Bastion.Domain.Auditing;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Accounts.Guests;
using Bastion.Server.Application.Accounts.Login;
using Bastion.Server.Application.Accounts.TwoFactor;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Friends.Search;
using Bastion.Server.Host.Accounts;
using Bastion.Server.Host.Tests.Fakes;
using CoreWCF;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;
using ContractEmailCodeNotSentReason = Bastion.Contracts.Accounts.EmailCodeNotSentReason;
using DomainEmailCodeNotSentReason = Bastion.Server.Application.Accounts.TwoFactor.EmailCodeNotSentReason;

namespace Bastion.Server.Host.Tests.Accounts;

public sealed class TestAccountService
{
    private const string Identifier = "luis_quo";
    private const string PaddedIdentifier = "  luis_quo  ";
    private const string Password = "Secret#2026";
    private const string SessionToken = "open-session-token";
    private const string PreferredLanguage = "es-MX";
    private const string GuestNickname = "Guest#3";
    private const string DeviceFingerprint = "test-device";
    private const string ClientVersion = "1.0.0";
    private const string MinimumVersion = "0.2.0";
    private const string FingerprintWithControlCharacter = "test-\ndevice";
    private const string VersionWithControlCharacter = "1.0\t.0";
    private const string CallerAddressOutsideCall = "0.0.0.0";
    private const string VerificationToken = "verification-token";
    private const string AuthenticatorCode = "123456";
    private const string EmailCode = "482913";
    private const char FillerCharacter = 'a';
    private const int LockMinutes = 15;
    private const int RemainingAttempts = 2;
    private const int RetryAfterMinutes = 42;
    private const int RetryAfterSeconds = 37;
    private const int TwoTries = 2;
    private const AccountRestriction UnknownRestriction = (AccountRestriction)99;
    private const TwoFactorCodeRejection UnknownCodeRejection = (TwoFactorCodeRejection)99;
    private const DomainEmailCodeNotSentReason UnknownNotSentReason = (DomainEmailCodeNotSentReason)99;

    private static readonly DateTime _now = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _verificationExpiry = new(2026, 12, 9, 18, 5, 0, DateTimeKind.Utc);
    private static readonly DateTime _suspensionEnd = new(2026, 12, 16, 18, 0, 0, DateTimeKind.Utc);
    private static readonly Version _minimumVersion = Version.Parse(MinimumVersion);
    private static readonly ClientDevice _device = new()
    {
        DeviceFingerprint = DeviceFingerprint,
        ClientVersion = ClientVersion,
    };

    private static readonly ClientConnection _connection = new(
        CallerAddressOutsideCall,
        DeviceFingerprint,
        ClientVersion);

    private static readonly PlayerCredentials _credentials = new()
    {
        Identifier = Identifier,
        Password = Password,
    };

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

    private static readonly LoggedInPlayer _noPlayer = new(string.Empty, string.Empty, string.Empty);

    private readonly ILoginService _loginService = Substitute.For<ILoginService>();
    private readonly IGuestEntryService _guestEntryService = Substitute.For<IGuestEntryService>();
    private readonly AccountService _accountService;

    public TestAccountService()
    {
        _loginService.LogIn(default!, default!).ReturnsForAnyArgs(_noPlayer);
        _loginService.CompleteLogIn(default!, default!, default).ReturnsForAnyArgs(_noPlayer);
        _loginService.CompleteLogInWithEmailCode(default!, default!, default).ReturnsForAnyArgs(_noPlayer);
        _guestEntryService.EnterAsGuest(default!, default).ReturnsForAnyArgs(_noPlayer);
        var clock = new FixedTimeProvider(_now);
        var changeRetry = new ConcurrentChangeRetry(Substitute.For<IUnitOfWork>());
        _accountService = new AccountService(_loginService, _guestEntryService, changeRetry, clock);
    }

    public static TheoryData<AccountRestriction, RestrictionReason> Restrictions => new()
    {
        { AccountRestriction.Locked, RestrictionReason.Locked },
        { AccountRestriction.Pending, RestrictionReason.Pending },
        { AccountRestriction.Suspended, RestrictionReason.Suspended },
        { AccountRestriction.Banned, RestrictionReason.Banned },
    };

    public static TheoryData<TwoFactorCodeRejection, LoginCodeRejectionReason> CodeRejections => new()
    {
        { TwoFactorCodeRejection.WrongCode, LoginCodeRejectionReason.WrongCode },
        { TwoFactorCodeRejection.AttemptsExhausted, LoginCodeRejectionReason.AttemptsExhausted },
        { TwoFactorCodeRejection.CodeAlreadyUsed, LoginCodeRejectionReason.CodeAlreadyUsed },
    };

    public static TheoryData<DomainEmailCodeNotSentReason, ContractEmailCodeNotSentReason> NotSentReasons => new()
    {
        { DomainEmailCodeNotSentReason.TooSoon, ContractEmailCodeNotSentReason.TooSoon },
        { DomainEmailCodeNotSentReason.DeliveryFailed, ContractEmailCodeNotSentReason.DeliveryFailed },
    };

    [Fact]
    public void LogIn_PaddedIdentifier_AsksWithTrimmedIdentifierAndSamePassword()
    {
        var credentials = new PlayerCredentials { Identifier = PaddedIdentifier, Password = Password };
        var expectedAttempt = new AccessAttempt(Identifier, _connection, _now);

        _accountService.LogIn(credentials, _device);

        _loginService.Received(1).LogIn(expectedAttempt, Password);
    }

    [Fact]
    public void LogIn_NullPassword_AsksWithEmptyPassword()
    {
        var credentials = new PlayerCredentials { Identifier = Identifier };

        _accountService.LogIn(credentials, _device);

        _loginService.Received(1).LogIn(Arg.Any<AccessAttempt>(), string.Empty);
    }

    [Fact]
    public void LogIn_DeviceWithControlCharacters_AsksWithoutThem()
    {
        var device = new ClientDevice
        {
            DeviceFingerprint = FingerprintWithControlCharacter,
            ClientVersion = VersionWithControlCharacter,
        };

        _accountService.LogIn(_credentials, device);

        _loginService.Received(1).LogIn(
            Arg.Is<AccessAttempt>(attempt => attempt.Connection == _connection),
            Arg.Any<string>());
    }

    [Fact]
    public void LogIn_DeviceTextsOverLimit_AsksWithTextsCutAtLimit()
    {
        var device = new ClientDevice
        {
            DeviceFingerprint = new string(FillerCharacter, ClientConnection.MaximumDeviceFingerprintLength + 1),
            ClientVersion = new string(FillerCharacter, ClientConnection.MaximumClientVersionLength + 1),
        };
        var expectedConnection = new ClientConnection(
            CallerAddressOutsideCall,
            new string(FillerCharacter, ClientConnection.MaximumDeviceFingerprintLength),
            new string(FillerCharacter, ClientConnection.MaximumClientVersionLength));

        _accountService.LogIn(_credentials, device);

        _loginService.Received(1).LogIn(
            Arg.Is<AccessAttempt>(attempt => attempt.Connection == expectedConnection),
            Arg.Any<string>());
    }

    [Fact]
    public void LogIn_DeviceWithoutTexts_AsksWithEmptyTexts()
    {
        var device = new ClientDevice();
        var expectedConnection = new ClientConnection(CallerAddressOutsideCall, string.Empty, string.Empty);

        _accountService.LogIn(_credentials, device);

        _loginService.Received(1).LogIn(
            Arg.Is<AccessAttempt>(attempt => attempt.Connection == expectedConnection),
            Arg.Any<string>());
    }

    [Fact]
    public void LogIn_NullCredentials_ThrowsInvalidCredentialsFault()
    {
        Action logIn = () => _accountService.LogIn(null, _device);

        Assert.Throws<FaultException<InvalidCredentialsFault>>(logIn);
    }

    [Fact]
    public void LogIn_NullDevice_ThrowsInvalidCredentialsFault()
    {
        Action logIn = () => _accountService.LogIn(_credentials, null);

        Assert.Throws<FaultException<InvalidCredentialsFault>>(logIn);
    }

    [Fact]
    public void LogIn_InvalidCredentials_ThrowsInvalidCredentialsFault()
    {
        _loginService.LogIn(default!, default!).ThrowsForAnyArgs(new InvalidCredentialsException());

        Action logIn = () => _accountService.LogIn(_credentials, _device);

        Assert.Throws<FaultException<InvalidCredentialsFault>>(logIn);
    }

    [Fact]
    public void LogIn_OutdatedClient_ThrowsFaultWithTheMinimumVersion()
    {
        _loginService.LogIn(default!, default!).ThrowsForAnyArgs(new OutdatedClientException(_minimumVersion));
        Action logIn = () => _accountService.LogIn(_credentials, _device);

        Exception? exception = Record.Exception(logIn);

        var fault = exception as FaultException<OutdatedClientFault>;
        Assert.Equal(MinimumVersion, fault?.Detail.MinimumVersion);
    }

    [Fact]
    public void EnterAsGuest_OutdatedClient_ThrowsOutdatedClientFault()
    {
        _guestEntryService.EnterAsGuest(default!, default).ThrowsForAnyArgs(new OutdatedClientException(_minimumVersion));

        Action enterAsGuest = () => _accountService.EnterAsGuest(_device);

        Assert.Throws<FaultException<OutdatedClientFault>>(enterAsGuest);
    }

    [Theory]
    [MemberData(nameof(Restrictions))]
    public void LogIn_AccountRestricted_ThrowsSameRestrictionAndLockMinutes(
        AccountRestriction restriction,
        RestrictionReason expectedReason)
    {
        _loginService.LogIn(default!, default!)
            .ThrowsForAnyArgs(new AccountRestrictedException(restriction, LockMinutes));
        Action logIn = () => _accountService.LogIn(_credentials, _device);

        Exception? exception = Record.Exception(logIn);

        var fault = exception as FaultException<AccountRestrictedFault>;
        Assert.Equal((expectedReason, LockMinutes), (fault?.Detail.Reason, fault?.Detail.LockMinutes));
    }

    [Fact]
    public void LogIn_SuspendedAccount_ThrowsFaultWithTheSuspensionEnd()
    {
        _loginService.LogIn(default!, default!)
            .ThrowsForAnyArgs(AccountRestrictedException.ForSuspension(_suspensionEnd));
        Action logIn = () => _accountService.LogIn(_credentials, _device);

        Exception? exception = Record.Exception(logIn);

        var fault = exception as FaultException<AccountRestrictedFault>;
        Assert.Equal(_suspensionEnd, fault?.Detail.SuspendedUntil);
    }

    [Fact]
    public void LogIn_UnknownRestriction_ThrowsArgumentOutOfRangeException()
    {
        _loginService.LogIn(default!, default!)
            .ThrowsForAnyArgs(new AccountRestrictedException(UnknownRestriction, LockMinutes));

        Action logIn = () => _accountService.LogIn(_credentials, _device);

        Assert.Throws<ArgumentOutOfRangeException>(logIn);
    }

    [Fact]
    public void LogIn_TwoFactorRequired_ThrowsFaultWithPendingVerification()
    {
        var pendingVerification = new PendingVerification(VerificationToken, _verificationExpiry);
        _loginService.LogIn(default!, default!).ThrowsForAnyArgs(new TwoFactorRequiredException(pendingVerification));
        Action logIn = () => _accountService.LogIn(_credentials, _device);

        Exception? exception = Record.Exception(logIn);

        var fault = exception as FaultException<TwoFactorRequiredFault>;
        Assert.Equal((VerificationToken, _verificationExpiry), (fault?.Detail.VerificationToken, fault?.Detail.ExpiresAt));
    }

    [Fact]
    public void LogIn_LoggedInPlayer_ReturnsSessionWithSameData()
    {
        var player = new LoggedInPlayer(SessionToken, Identifier, PreferredLanguage);
        _loginService.LogIn(default!, default!).ReturnsForAnyArgs(player);

        PlayerSession session = _accountService.LogIn(_credentials, _device);

        Assert.Equal((SessionToken, Identifier, PreferredLanguage, false), SummarizeSession(session));
    }

    [Fact]
    public void CompleteLogIn_Answer_AsksWithSameAnswerConnectionAndClockTime()
    {
        var expectedAnswer = new VerificationAnswer(VerificationToken, AuthenticatorCode);

        _accountService.CompleteLogIn(_answer, _device);

        _loginService.Received(1).CompleteLogIn(expectedAnswer, _connection, _now);
    }

    [Fact]
    public void CompleteLogIn_AnswerWithoutValues_AsksWithEmptyValues()
    {
        var answer = new AuthenticatorAnswer();
        var expectedAnswer = new VerificationAnswer(string.Empty, string.Empty);

        _accountService.CompleteLogIn(answer, _device);

        _loginService.Received(1).CompleteLogIn(expectedAnswer, Arg.Any<ClientConnection>(), Arg.Any<DateTime>());
    }

    [Fact]
    public void CompleteLogIn_NullDevice_ThrowsInvalidVerificationFault()
    {
        Action completeLogIn = () => _accountService.CompleteLogIn(_answer, null);

        Assert.Throws<FaultException<InvalidVerificationFault>>(completeLogIn);
    }

    [Fact]
    public void CompleteLogIn_NullAnswer_ThrowsInvalidVerificationFault()
    {
        Action completeLogIn = () => _accountService.CompleteLogIn(null, _device);

        Assert.Throws<FaultException<InvalidVerificationFault>>(completeLogIn);
    }

    [Fact]
    public void CompleteLogIn_InvalidVerification_ThrowsInvalidVerificationFault()
    {
        _loginService.CompleteLogIn(default!, default!, default).ThrowsForAnyArgs(new InvalidVerificationException());

        Action completeLogIn = () => _accountService.CompleteLogIn(_answer, _device);

        Assert.Throws<FaultException<InvalidVerificationFault>>(completeLogIn);
    }

    [Theory]
    [MemberData(nameof(CodeRejections))]
    public void CompleteLogIn_CodeRejected_ThrowsSameRejectionAndRemainingAttempts(
        TwoFactorCodeRejection rejection,
        LoginCodeRejectionReason expectedReason)
    {
        _loginService.CompleteLogIn(default!, default!, default)
            .ThrowsForAnyArgs(new TwoFactorCodeRejectedException(rejection, RemainingAttempts));
        Action completeLogIn = () => _accountService.CompleteLogIn(_answer, _device);

        Exception? exception = Record.Exception(completeLogIn);

        var fault = exception as FaultException<LoginCodeRejectedFault>;
        Assert.Equal((expectedReason, RemainingAttempts), (fault?.Detail.Reason, fault?.Detail.RemainingAttempts));
    }

    [Fact]
    public void CompleteLogIn_UnknownCodeRejection_ThrowsArgumentOutOfRangeException()
    {
        _loginService.CompleteLogIn(default!, default!, default)
            .ThrowsForAnyArgs(new TwoFactorCodeRejectedException(UnknownCodeRejection, RemainingAttempts));

        Action completeLogIn = () => _accountService.CompleteLogIn(_answer, _device);

        Assert.Throws<ArgumentOutOfRangeException>(completeLogIn);
    }

    [Fact]
    public void CompleteLogIn_AccountRestricted_ThrowsAccountRestrictedFault()
    {
        _loginService.CompleteLogIn(default!, default!, default)
            .ThrowsForAnyArgs(new AccountRestrictedException(AccountRestriction.Locked, LockMinutes));

        Action completeLogIn = () => _accountService.CompleteLogIn(_answer, _device);

        Assert.Throws<FaultException<AccountRestrictedFault>>(completeLogIn);
    }

    [Fact]
    public void LogIn_ConcurrentChange_TriesOnceMore()
    {
        _loginService.LogIn(default!, default!).ReturnsForAnyArgs(_ => throw new ConcurrentChangeException(), _ => _noPlayer);

        _accountService.LogIn(_credentials, _device);

        _loginService.ReceivedWithAnyArgs(TwoTries).LogIn(default!, default!);
    }

    [Fact]
    public void CompleteLogIn_ConcurrentChange_TriesOnceMore()
    {
        _loginService.CompleteLogIn(default!, default!, default)
            .ReturnsForAnyArgs(_ => throw new ConcurrentChangeException(), _ => _noPlayer);

        _accountService.CompleteLogIn(_answer, _device);

        _loginService.ReceivedWithAnyArgs(TwoTries).CompleteLogIn(default!, default!, default);
    }

    [Fact]
    public void CompleteLogIn_TwoConcurrentChanges_ThrowsUntypedFault()
    {
        _loginService.CompleteLogIn(default!, default!, default).ThrowsForAnyArgs(new ConcurrentChangeException());

        Action completeLogIn = () => _accountService.CompleteLogIn(_answer, _device);

        Assert.Throws<FaultException>(completeLogIn);
    }

    [Fact]
    public void CompleteLogIn_UnreadableAuthenticatorKey_ThrowsUntypedFault()
    {
        _loginService.CompleteLogIn(default!, default!, default).ThrowsForAnyArgs(new CryptographicException());

        Action completeLogIn = () => _accountService.CompleteLogIn(_answer, _device);

        Assert.Throws<FaultException>(completeLogIn);
    }

    [Fact]
    public void CompleteLogIn_DatabaseFailure_LeavesFailureToFaultHandler()
    {
        _loginService.CompleteLogIn(default!, default!, default).ThrowsForAnyArgs(new FakeDbException());

        Action completeLogIn = () => _accountService.CompleteLogIn(_answer, _device);

        Assert.Throws<FakeDbException>(completeLogIn);
    }

    [Fact]
    public void CompleteLogIn_LoggedInPlayer_ReturnsSessionWithSameData()
    {
        var player = new LoggedInPlayer(SessionToken, Identifier, PreferredLanguage);
        _loginService.CompleteLogIn(default!, default!, default).ReturnsForAnyArgs(player);

        PlayerSession session = _accountService.CompleteLogIn(_answer, _device);

        Assert.Equal((SessionToken, Identifier, PreferredLanguage, false), SummarizeSession(session));
    }

    [Fact]
    public void SendLoginEmailCode_VerificationToken_AsksWithSameTokenConnectionAndClockTime()
    {
        _accountService.SendLoginEmailCode(VerificationToken, _device);

        _loginService.Received(1).SendEmailCode(VerificationToken, _connection, _now);
    }

    [Fact]
    public void SendLoginEmailCode_NullVerificationToken_ThrowsInvalidVerificationFault()
    {
        Action sendEmailCode = () => _accountService.SendLoginEmailCode(null, _device);

        Assert.Throws<FaultException<InvalidVerificationFault>>(sendEmailCode);
    }

    [Fact]
    public void SendLoginEmailCode_NullDevice_ThrowsInvalidVerificationFault()
    {
        Action sendEmailCode = () => _accountService.SendLoginEmailCode(VerificationToken, null);

        Assert.Throws<FaultException<InvalidVerificationFault>>(sendEmailCode);
    }

    [Fact]
    public void SendLoginEmailCode_InvalidVerification_ThrowsInvalidVerificationFault()
    {
        _loginService
            .WhenForAnyArgs(service => service.SendEmailCode(default!, default!, default))
            .Throw(new InvalidVerificationException());

        Action sendEmailCode = () => _accountService.SendLoginEmailCode(VerificationToken, _device);

        Assert.Throws<FaultException<InvalidVerificationFault>>(sendEmailCode);
    }

    [Fact]
    public void SendLoginEmailCode_AccountRestricted_ThrowsAccountRestrictedFault()
    {
        _loginService
            .WhenForAnyArgs(service => service.SendEmailCode(default!, default!, default))
            .Throw(new AccountRestrictedException(AccountRestriction.Locked, LockMinutes));

        Action sendEmailCode = () => _accountService.SendLoginEmailCode(VerificationToken, _device);

        Assert.Throws<FaultException<AccountRestrictedFault>>(sendEmailCode);
    }

    [Theory]
    [MemberData(nameof(NotSentReasons))]
    public void SendLoginEmailCode_EmailCodeNotSent_ThrowsSameReasonAndRetrySeconds(
        DomainEmailCodeNotSentReason reason,
        ContractEmailCodeNotSentReason expectedReason)
    {
        _loginService
            .WhenForAnyArgs(service => service.SendEmailCode(default!, default!, default))
            .Throw(new EmailCodeNotSentException(reason, RetryAfterSeconds));
        Action sendEmailCode = () => _accountService.SendLoginEmailCode(VerificationToken, _device);

        Exception? exception = Record.Exception(sendEmailCode);

        var fault = exception as FaultException<EmailCodeNotSentFault>;
        Assert.Equal((expectedReason, RetryAfterSeconds), (fault?.Detail.Reason, fault?.Detail.RetryAfterSeconds));
    }

    [Fact]
    public void SendLoginEmailCode_UnknownNotSentReason_ThrowsArgumentOutOfRangeException()
    {
        _loginService
            .WhenForAnyArgs(service => service.SendEmailCode(default!, default!, default))
            .Throw(new EmailCodeNotSentException(UnknownNotSentReason, RetryAfterSeconds));

        Action sendEmailCode = () => _accountService.SendLoginEmailCode(VerificationToken, _device);

        Assert.Throws<ArgumentOutOfRangeException>(sendEmailCode);
    }

    [Fact]
    public void SendLoginEmailCode_DatabaseFailure_LeavesFailureToFaultHandler()
    {
        _loginService
            .WhenForAnyArgs(service => service.SendEmailCode(default!, default!, default))
            .Throw(new FakeDbException());

        Action sendEmailCode = () => _accountService.SendLoginEmailCode(VerificationToken, _device);

        Assert.Throws<FakeDbException>(sendEmailCode);
    }

    [Fact]
    public void CompleteLogInWithEmailCode_Answer_AsksWithSameAnswerConnectionAndClockTime()
    {
        var expectedAnswer = new VerificationAnswer(VerificationToken, EmailCode);

        _accountService.CompleteLogInWithEmailCode(_emailAnswer, _device);

        _loginService.Received(1).CompleteLogInWithEmailCode(expectedAnswer, _connection, _now);
    }

    [Fact]
    public void CompleteLogInWithEmailCode_AnswerWithoutValues_AsksWithEmptyValues()
    {
        var answer = new EmailCodeAnswer();
        var expectedAnswer = new VerificationAnswer(string.Empty, string.Empty);

        _accountService.CompleteLogInWithEmailCode(answer, _device);

        _loginService.Received(1)
            .CompleteLogInWithEmailCode(expectedAnswer, Arg.Any<ClientConnection>(), Arg.Any<DateTime>());
    }

    [Fact]
    public void CompleteLogInWithEmailCode_NullDevice_ThrowsInvalidVerificationFault()
    {
        Action completeLogIn = () => _accountService.CompleteLogInWithEmailCode(_emailAnswer, null);

        Assert.Throws<FaultException<InvalidVerificationFault>>(completeLogIn);
    }

    [Fact]
    public void CompleteLogInWithEmailCode_NullAnswer_ThrowsInvalidVerificationFault()
    {
        Action completeLogIn = () => _accountService.CompleteLogInWithEmailCode(null, _device);

        Assert.Throws<FaultException<InvalidVerificationFault>>(completeLogIn);
    }

    [Fact]
    public void CompleteLogInWithEmailCode_InvalidVerification_ThrowsInvalidVerificationFault()
    {
        _loginService.CompleteLogInWithEmailCode(default!, default!, default)
            .ThrowsForAnyArgs(new InvalidVerificationException());

        Action completeLogIn = () => _accountService.CompleteLogInWithEmailCode(_emailAnswer, _device);

        Assert.Throws<FaultException<InvalidVerificationFault>>(completeLogIn);
    }

    [Theory]
    [MemberData(nameof(CodeRejections))]
    public void CompleteLogInWithEmailCode_CodeRejected_ThrowsSameRejectionAndRemainingAttempts(
        TwoFactorCodeRejection rejection,
        LoginCodeRejectionReason expectedReason)
    {
        _loginService.CompleteLogInWithEmailCode(default!, default!, default)
            .ThrowsForAnyArgs(new TwoFactorCodeRejectedException(rejection, RemainingAttempts));
        Action completeLogIn = () => _accountService.CompleteLogInWithEmailCode(_emailAnswer, _device);

        Exception? exception = Record.Exception(completeLogIn);

        var fault = exception as FaultException<LoginCodeRejectedFault>;
        Assert.Equal((expectedReason, RemainingAttempts), (fault?.Detail.Reason, fault?.Detail.RemainingAttempts));
    }

    [Fact]
    public void CompleteLogInWithEmailCode_AccountRestricted_ThrowsAccountRestrictedFault()
    {
        _loginService.CompleteLogInWithEmailCode(default!, default!, default)
            .ThrowsForAnyArgs(new AccountRestrictedException(AccountRestriction.Locked, LockMinutes));

        Action completeLogIn = () => _accountService.CompleteLogInWithEmailCode(_emailAnswer, _device);

        Assert.Throws<FaultException<AccountRestrictedFault>>(completeLogIn);
    }

    [Fact]
    public void CompleteLogInWithEmailCode_DatabaseFailure_LeavesFailureToFaultHandler()
    {
        _loginService.CompleteLogInWithEmailCode(default!, default!, default).ThrowsForAnyArgs(new FakeDbException());

        Action completeLogIn = () => _accountService.CompleteLogInWithEmailCode(_emailAnswer, _device);

        Assert.Throws<FakeDbException>(completeLogIn);
    }

    [Fact]
    public void CompleteLogInWithEmailCode_LoggedInPlayer_ReturnsSessionWithSameData()
    {
        var player = new LoggedInPlayer(SessionToken, Identifier, PreferredLanguage);
        _loginService.CompleteLogInWithEmailCode(default!, default!, default).ReturnsForAnyArgs(player);

        PlayerSession session = _accountService.CompleteLogInWithEmailCode(_emailAnswer, _device);

        Assert.Equal((SessionToken, Identifier, PreferredLanguage, false), SummarizeSession(session));
    }

    [Fact]
    public void AbandonLogIn_VerificationToken_AsksWithSameTokenConnectionAndClockTime()
    {
        _accountService.AbandonLogIn(VerificationToken, _device);

        _loginService.Received(1).AbandonLogIn(VerificationToken, _connection, _now);
    }

    [Fact]
    public void AbandonLogIn_TwoConcurrentChanges_TriesTwiceWithoutFailing()
    {
        _loginService.WhenForAnyArgs(service => service.AbandonLogIn(default!, default!, default))
            .Throw(new ConcurrentChangeException());

        _accountService.AbandonLogIn(VerificationToken, _device);

        _loginService.ReceivedWithAnyArgs(TwoTries).AbandonLogIn(default!, default!, default);
    }

    [Fact]
    public void AbandonLogIn_NullVerificationToken_DoesNotAskApplication()
    {
        _accountService.AbandonLogIn(null, _device);

        Assert.Empty(_loginService.ReceivedCalls());
    }

    [Fact]
    public void AbandonLogIn_NullDevice_DoesNotAskApplication()
    {
        _accountService.AbandonLogIn(VerificationToken, null);

        Assert.Empty(_loginService.ReceivedCalls());
    }

    [Fact]
    public void EnterAsGuest_Device_AsksWithSameConnectionAndClockTime()
    {
        _accountService.EnterAsGuest(_device);

        _guestEntryService.Received(1).EnterAsGuest(_connection, _now);
    }

    [Fact]
    public void EnterAsGuest_NullDevice_ThrowsInvalidCredentialsFault()
    {
        Action enterAsGuest = () => _accountService.EnterAsGuest(null);

        Assert.Throws<FaultException<InvalidCredentialsFault>>(enterAsGuest);
    }

    [Fact]
    public void EnterAsGuest_EntryLimitReached_ThrowsFaultWithRetryMinutes()
    {
        _guestEntryService.EnterAsGuest(default!, default)
            .ThrowsForAnyArgs(new GuestEntryRejectedException(RetryAfterMinutes));
        Action enterAsGuest = () => _accountService.EnterAsGuest(_device);

        Exception? exception = Record.Exception(enterAsGuest);

        var fault = exception as FaultException<GuestEntryRejectedFault>;
        Assert.Equal(RetryAfterMinutes, fault?.Detail.RetryAfterMinutes);
    }

    [Fact]
    public void EnterAsGuest_NoFreeFriendCode_ThrowsUntypedFault()
    {
        _guestEntryService.EnterAsGuest(default!, default).ThrowsForAnyArgs(new FriendCodeUnavailableException());

        Action enterAsGuest = () => _accountService.EnterAsGuest(_device);

        Assert.Throws<FaultException>(enterAsGuest);
    }

    [Fact]
    public void EnterAsGuest_GuestNicknameTaken_ThrowsUntypedFault()
    {
        _guestEntryService.EnterAsGuest(default!, default)
            .ThrowsForAnyArgs(new DuplicateAccountFieldException(AccountUniqueField.Nickname));

        Action enterAsGuest = () => _accountService.EnterAsGuest(_device);

        Assert.Throws<FaultException>(enterAsGuest);
    }

    [Fact]
    public void EnterAsGuest_Guest_ReturnsGuestSession()
    {
        var guest = new LoggedInPlayer(SessionToken, GuestNickname, PreferredLanguage) { IsGuest = true };
        _guestEntryService.EnterAsGuest(default!, default).ReturnsForAnyArgs(guest);

        PlayerSession session = _accountService.EnterAsGuest(_device);

        Assert.Equal((SessionToken, GuestNickname, PreferredLanguage, true), SummarizeSession(session));
    }

    private static (string?, string?, string?, bool) SummarizeSession(PlayerSession session)
    {
        return (session.Token, session.Nickname, session.PreferredLanguage, session.IsGuest);
    }
}
