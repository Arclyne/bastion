using System;
using System.Security.Cryptography;
using Bastion.Contracts.Accounts;
using Bastion.Domain.Auditing;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Friends;
using Bastion.Server.Host.Accounts;
using Bastion.Server.Host.Tests.Fakes;
using CoreWCF;
using Microsoft.EntityFrameworkCore;
using Xunit;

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
    private const string FingerprintWithControlCharacter = "test-\ndevice";
    private const string VersionWithControlCharacter = "1.0\t.0";
    private const string CallerAddressOutsideCall = "0.0.0.0";
    private const string VerificationToken = "verification-token";
    private const string AuthenticatorCode = "123456";
    private const char FillerCharacter = 'a';
    private const int LockMinutes = 15;
    private const int RemainingAttempts = 2;
    private const int RetryAfterMinutes = 42;
    private const int NoCalls = 0;
    private const AccountRestriction UnknownRestriction = (AccountRestriction)99;
    private const AuthenticatorCodeRejection UnknownCodeRejection = (AuthenticatorCodeRejection)99;

    private static readonly DateTime _now = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _verificationExpiry = new(2026, 12, 9, 18, 5, 0, DateTimeKind.Utc);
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

    private readonly FakeLoginService _loginService = new();
    private readonly FakeGuestEntryService _guestEntryService = new();
    private readonly AccountService _accountService;

    public TestAccountService()
    {
        var clock = new FixedTimeProvider(_now);
        _accountService = new AccountService(_loginService, _guestEntryService, clock);
    }

    public static TheoryData<AccountRestriction, RestrictionReason> Restrictions => new()
    {
        { AccountRestriction.Locked, RestrictionReason.Locked },
        { AccountRestriction.Pending, RestrictionReason.Pending },
        { AccountRestriction.Suspended, RestrictionReason.Suspended },
        { AccountRestriction.Banned, RestrictionReason.Banned },
    };

    public static TheoryData<AuthenticatorCodeRejection, LoginCodeRejectionReason> CodeRejections => new()
    {
        { AuthenticatorCodeRejection.WrongCode, LoginCodeRejectionReason.WrongCode },
        { AuthenticatorCodeRejection.AttemptsExhausted, LoginCodeRejectionReason.AttemptsExhausted },
        { AuthenticatorCodeRejection.CodeAlreadyUsed, LoginCodeRejectionReason.CodeAlreadyUsed },
    };

    [Fact]
    public void LogIn_PaddedIdentifier_AsksWithTrimmedIdentifierAndSamePassword()
    {
        var credentials = new PlayerCredentials { Identifier = PaddedIdentifier, Password = Password };
        var expectedAttempt = new AccessAttempt(Identifier, _connection, _now);

        _accountService.LogIn(credentials, _device);

        Assert.Equal((expectedAttempt, Password), (_loginService.ReceivedAttempt, _loginService.ReceivedPassword));
    }

    [Fact]
    public void LogIn_NullPassword_AsksWithEmptyPassword()
    {
        var credentials = new PlayerCredentials { Identifier = Identifier };

        _accountService.LogIn(credentials, _device);

        Assert.Equal(string.Empty, _loginService.ReceivedPassword);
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

        Assert.Equal(_connection, _loginService.ReceivedAttempt.Connection);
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

        Assert.Equal(expectedConnection, _loginService.ReceivedAttempt.Connection);
    }

    [Fact]
    public void LogIn_DeviceWithoutTexts_AsksWithEmptyTexts()
    {
        var device = new ClientDevice();
        var expectedConnection = new ClientConnection(CallerAddressOutsideCall, string.Empty, string.Empty);

        _accountService.LogIn(_credentials, device);

        Assert.Equal(expectedConnection, _loginService.ReceivedAttempt.Connection);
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
        _loginService.Failure = new InvalidCredentialsException();

        Action logIn = () => _accountService.LogIn(_credentials, _device);

        Assert.Throws<FaultException<InvalidCredentialsFault>>(logIn);
    }

    [Theory]
    [MemberData(nameof(Restrictions))]
    public void LogIn_AccountRestricted_ThrowsSameRestrictionAndLockMinutes(
        AccountRestriction restriction,
        RestrictionReason expectedReason)
    {
        _loginService.Failure = new AccountRestrictedException(restriction, LockMinutes);
        Action logIn = () => _accountService.LogIn(_credentials, _device);

        Exception? exception = Record.Exception(logIn);

        var fault = exception as FaultException<AccountRestrictedFault>;
        Assert.Equal((expectedReason, LockMinutes), (fault?.Detail.Reason, fault?.Detail.LockMinutes));
    }

    [Fact]
    public void LogIn_UnknownRestriction_ThrowsArgumentOutOfRangeException()
    {
        _loginService.Failure = new AccountRestrictedException(UnknownRestriction, LockMinutes);

        Action logIn = () => _accountService.LogIn(_credentials, _device);

        Assert.Throws<ArgumentOutOfRangeException>(logIn);
    }

    [Fact]
    public void LogIn_TwoFactorRequired_ThrowsFaultWithPendingVerification()
    {
        var pendingVerification = new PendingVerification(VerificationToken, _verificationExpiry);
        _loginService.Failure = new TwoFactorRequiredException(pendingVerification);
        Action logIn = () => _accountService.LogIn(_credentials, _device);

        Exception? exception = Record.Exception(logIn);

        var fault = exception as FaultException<TwoFactorRequiredFault>;
        Assert.Equal((VerificationToken, _verificationExpiry), (fault?.Detail.VerificationToken, fault?.Detail.ExpiresAt));
    }

    [Fact]
    public void LogIn_DatabaseFailure_ThrowsUntypedFault()
    {
        _loginService.Failure = new FakeDbException();

        Action logIn = () => _accountService.LogIn(_credentials, _device);

        Assert.Throws<FaultException>(logIn);
    }

    [Fact]
    public void LogIn_SaveFailure_ThrowsUntypedFault()
    {
        _loginService.Failure = new DbUpdateException();

        Action logIn = () => _accountService.LogIn(_credentials, _device);

        Assert.Throws<FaultException>(logIn);
    }

    [Fact]
    public void LogIn_DatabaseFailure_KeepsDatabaseMessageOut()
    {
        _loginService.Failure = new FakeDbException();
        Action logIn = () => _accountService.LogIn(_credentials, _device);

        Exception? exception = Record.Exception(logIn);

        Assert.DoesNotContain(FakeDbException.UnreachableDatabaseMessage, exception?.Message);
    }

    [Fact]
    public void LogIn_LoggedInPlayer_ReturnsSessionWithSameData()
    {
        _loginService.PlayerAnswer = new LoggedInPlayer(SessionToken, Identifier, PreferredLanguage);

        PlayerSession session = _accountService.LogIn(_credentials, _device);

        Assert.Equal((SessionToken, Identifier, PreferredLanguage, false), SummarizeSession(session));
    }

    [Fact]
    public void CompleteLogIn_Answer_AsksWithSameAnswerConnectionAndClockTime()
    {
        var expectedAnswer = new VerificationAnswer(VerificationToken, AuthenticatorCode);

        _accountService.CompleteLogIn(_answer, _device);

        Assert.Equal((expectedAnswer, _connection, _now), SummarizeCompletedLogIn());
    }

    [Fact]
    public void CompleteLogIn_AnswerWithoutValues_AsksWithEmptyValues()
    {
        var answer = new AuthenticatorAnswer();
        var expectedAnswer = new VerificationAnswer(string.Empty, string.Empty);

        _accountService.CompleteLogIn(answer, _device);

        Assert.Equal(expectedAnswer, _loginService.ReceivedAnswer);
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
        _loginService.Failure = new InvalidVerificationException();

        Action completeLogIn = () => _accountService.CompleteLogIn(_answer, _device);

        Assert.Throws<FaultException<InvalidVerificationFault>>(completeLogIn);
    }

    [Theory]
    [MemberData(nameof(CodeRejections))]
    public void CompleteLogIn_CodeRejected_ThrowsSameRejectionAndRemainingAttempts(
        AuthenticatorCodeRejection rejection,
        LoginCodeRejectionReason expectedReason)
    {
        _loginService.Failure = new AuthenticatorCodeRejectedException(rejection, RemainingAttempts);
        Action completeLogIn = () => _accountService.CompleteLogIn(_answer, _device);

        Exception? exception = Record.Exception(completeLogIn);

        var fault = exception as FaultException<LoginCodeRejectedFault>;
        Assert.Equal((expectedReason, RemainingAttempts), (fault?.Detail.Reason, fault?.Detail.RemainingAttempts));
    }

    [Fact]
    public void CompleteLogIn_UnknownCodeRejection_ThrowsArgumentOutOfRangeException()
    {
        _loginService.Failure = new AuthenticatorCodeRejectedException(UnknownCodeRejection, RemainingAttempts);

        Action completeLogIn = () => _accountService.CompleteLogIn(_answer, _device);

        Assert.Throws<ArgumentOutOfRangeException>(completeLogIn);
    }

    [Fact]
    public void CompleteLogIn_AccountRestricted_ThrowsAccountRestrictedFault()
    {
        _loginService.Failure = new AccountRestrictedException(AccountRestriction.Locked, LockMinutes);

        Action completeLogIn = () => _accountService.CompleteLogIn(_answer, _device);

        Assert.Throws<FaultException<AccountRestrictedFault>>(completeLogIn);
    }

    [Fact]
    public void CompleteLogIn_UnreadableAuthenticatorKey_ThrowsUntypedFault()
    {
        _loginService.Failure = new CryptographicException();

        Action completeLogIn = () => _accountService.CompleteLogIn(_answer, _device);

        Assert.Throws<FaultException>(completeLogIn);
    }

    [Fact]
    public void CompleteLogIn_DatabaseFailure_ThrowsUntypedFault()
    {
        _loginService.Failure = new FakeDbException();

        Action completeLogIn = () => _accountService.CompleteLogIn(_answer, _device);

        Assert.Throws<FaultException>(completeLogIn);
    }

    [Fact]
    public void CompleteLogIn_LoggedInPlayer_ReturnsSessionWithSameData()
    {
        _loginService.PlayerAnswer = new LoggedInPlayer(SessionToken, Identifier, PreferredLanguage);

        PlayerSession session = _accountService.CompleteLogIn(_answer, _device);

        Assert.Equal((SessionToken, Identifier, PreferredLanguage, false), SummarizeSession(session));
    }

    [Fact]
    public void AbandonLogIn_VerificationToken_AsksWithSameTokenConnectionAndClockTime()
    {
        _accountService.AbandonLogIn(VerificationToken, _device);

        Assert.Equal((VerificationToken, _connection, _now), SummarizeAbandonedLogIn());
    }

    [Fact]
    public void AbandonLogIn_NullVerificationToken_DoesNotAskApplication()
    {
        _accountService.AbandonLogIn(null, _device);

        Assert.Equal(NoCalls, _loginService.CallCount);
    }

    [Fact]
    public void AbandonLogIn_NullDevice_DoesNotAskApplication()
    {
        _accountService.AbandonLogIn(VerificationToken, null);

        Assert.Equal(NoCalls, _loginService.CallCount);
    }

    [Fact]
    public void AbandonLogIn_DatabaseFailure_ThrowsNothing()
    {
        _loginService.Failure = new FakeDbException();
        Action abandonLogIn = () => _accountService.AbandonLogIn(VerificationToken, _device);

        Exception? exception = Record.Exception(abandonLogIn);

        Assert.Null(exception);
    }

    [Fact]
    public void AbandonLogIn_SaveFailure_ThrowsNothing()
    {
        _loginService.Failure = new DbUpdateException();
        Action abandonLogIn = () => _accountService.AbandonLogIn(VerificationToken, _device);

        Exception? exception = Record.Exception(abandonLogIn);

        Assert.Null(exception);
    }

    [Fact]
    public void EnterAsGuest_Device_AsksWithSameConnectionAndClockTime()
    {
        _accountService.EnterAsGuest(_device);

        Assert.Equal((_connection, _now), (_guestEntryService.ReceivedConnection, _guestEntryService.ReceivedNow));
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
        _guestEntryService.Failure = new GuestEntryRejectedException(RetryAfterMinutes);
        Action enterAsGuest = () => _accountService.EnterAsGuest(_device);

        Exception? exception = Record.Exception(enterAsGuest);

        var fault = exception as FaultException<GuestEntryRejectedFault>;
        Assert.Equal(RetryAfterMinutes, fault?.Detail.RetryAfterMinutes);
    }

    [Fact]
    public void EnterAsGuest_NoFreeFriendCode_ThrowsUntypedFault()
    {
        _guestEntryService.Failure = new FriendCodeUnavailableException();

        Action enterAsGuest = () => _accountService.EnterAsGuest(_device);

        Assert.Throws<FaultException>(enterAsGuest);
    }

    [Fact]
    public void EnterAsGuest_GuestNicknameTaken_ThrowsUntypedFault()
    {
        _guestEntryService.Failure = new DuplicateAccountFieldException(AccountUniqueField.Nickname);

        Action enterAsGuest = () => _accountService.EnterAsGuest(_device);

        Assert.Throws<FaultException>(enterAsGuest);
    }

    [Fact]
    public void EnterAsGuest_DatabaseFailure_ThrowsUntypedFault()
    {
        _guestEntryService.Failure = new FakeDbException();

        Action enterAsGuest = () => _accountService.EnterAsGuest(_device);

        Assert.Throws<FaultException>(enterAsGuest);
    }

    [Fact]
    public void EnterAsGuest_Guest_ReturnsGuestSession()
    {
        _guestEntryService.GuestAnswer = new LoggedInPlayer(SessionToken, GuestNickname, PreferredLanguage)
        {
            IsGuest = true,
        };

        PlayerSession session = _accountService.EnterAsGuest(_device);

        Assert.Equal((SessionToken, GuestNickname, PreferredLanguage, true), SummarizeSession(session));
    }

    private static (string?, string?, string?, bool) SummarizeSession(PlayerSession session)
    {
        return (session.Token, session.Nickname, session.PreferredLanguage, session.IsGuest);
    }

    private (VerificationAnswer, ClientConnection, DateTime) SummarizeCompletedLogIn()
    {
        return (_loginService.ReceivedAnswer, _loginService.ReceivedConnection, _loginService.ReceivedNow);
    }

    private (string, ClientConnection, DateTime) SummarizeAbandonedLogIn()
    {
        return (_loginService.ReceivedVerificationToken, _loginService.ReceivedConnection, _loginService.ReceivedNow);
    }
}
