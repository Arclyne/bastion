using System;
using System.ServiceModel;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Tests.Fakes;
using Bastion.Contracts.Accounts;
using Xunit;

namespace Bastion.Client.Tests.Accounts;

public sealed class TestAccountClient
{
    private const string SessionToken = "session-token";
    private const string GuestNickname = "Guest#3";
    private const string RegisteredNickname = "marta_muros";
    private const string DefaultLanguage = "en";
    private const string Identifier = "marta_muros";
    private const string Password = "Secret#2026";
    private const int RetryAfterMinutes = 42;
    private const string VerificationToken = "verification-token";
    private const string AuthenticatorCode = "123456";
    private const RestrictionReason UnknownRestriction = (RestrictionReason)99;
    private const LoginCodeRejectionReason UnknownLoginCodeReason = (LoginCodeRejectionReason)99;

    private static readonly LoginCredentials _credentials = new(Identifier, Password);
    private static readonly DateTime _verificationExpiry = new(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc);
    private static readonly PendingVerification _pendingVerification =
        new(VerificationToken, _verificationExpiry);

    private readonly FakeAccountService _service = new();
    private readonly AccountClient _accountClient;

    public TestAccountClient()
    {
        var channel = new FakeServiceChannel<IAccountService>(_service);
        _accountClient = new AccountClient(channel);
    }

    public static TheoryData<RestrictionReason> RestrictionReasons =>
        EnumTheoryData.ListAllValues<RestrictionReason>();

    public static TheoryData<LoginCodeRejectionReason> LoginCodeRejectionReasons =>
        EnumTheoryData.ListAllValues<LoginCodeRejectionReason>();

    [Theory]
    [MemberData(nameof(RestrictionReasons))]
    public void LogIn_RestrictedFault_ThrowsSameRestriction(RestrictionReason reason)
    {
        var fault = new AccountRestrictedFault { Reason = reason };
        _service.Failure = new FaultException<AccountRestrictedFault>(fault);
        Action logIn = () => _accountClient.LogIn(_credentials);

        Exception? exception = Record.Exception(logIn);

        var rejected = exception as AccountRestrictedException;
        Assert.Equal(reason.ToString(), rejected?.Restriction.ToString());
    }

    [Fact]
    public void LogIn_UnknownRestrictionReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new AccountRestrictedFault { Reason = UnknownRestriction };
        _service.Failure = new FaultException<AccountRestrictedFault>(fault);

        Action logIn = () => _accountClient.LogIn(_credentials);

        Assert.Throws<ArgumentOutOfRangeException>(logIn);
    }

    [Theory]
    [MemberData(nameof(LoginCodeRejectionReasons))]
    public void CompleteLogIn_RejectedFault_ThrowsSameRejection(LoginCodeRejectionReason reason)
    {
        var fault = new LoginCodeRejectedFault { Reason = reason };
        _service.Failure = new FaultException<LoginCodeRejectedFault>(fault);
        Action completeLogIn = () => _accountClient.CompleteLogIn(_pendingVerification, AuthenticatorCode);

        Exception? exception = Record.Exception(completeLogIn);

        var rejected = exception as LoginCodeRejectedException;
        Assert.Equal(reason.ToString(), rejected?.Rejection.ToString());
    }

    [Fact]
    public void CompleteLogIn_UnknownRejectionReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new LoginCodeRejectedFault { Reason = UnknownLoginCodeReason };
        _service.Failure = new FaultException<LoginCodeRejectedFault>(fault);

        Action completeLogIn = () => _accountClient.CompleteLogIn(_pendingVerification, AuthenticatorCode);

        Assert.Throws<ArgumentOutOfRangeException>(completeLogIn);
    }

    [Fact]
    public void EnterAsGuest_GuestSession_MarksTheSessionAsGuest()
    {
        _service.Session = CreateSession(GuestNickname, isGuest: true);

        LoggedInSession session = _accountClient.EnterAsGuest();

        Assert.True(session.IsGuest);
    }

    [Fact]
    public void EnterAsGuest_GuestSession_KeepsTheGuestNickname()
    {
        _service.Session = CreateSession(GuestNickname, isGuest: true);

        LoggedInSession session = _accountClient.EnterAsGuest();

        Assert.Equal(GuestNickname, session.Nickname);
    }

    [Fact]
    public void EnterAsGuest_AnyCall_SendsTheClientDevice()
    {
        _service.Session = CreateSession(GuestNickname, isGuest: true);

        _accountClient.EnterAsGuest();

        Assert.NotNull(_service.LastDevice);
    }

    [Fact]
    public void EnterAsGuest_AddressLimitFault_ThrowsGuestEntryRejectedException()
    {
        var fault = new GuestEntryRejectedFault { RetryAfterMinutes = RetryAfterMinutes };
        _service.Failure = new FaultException<GuestEntryRejectedFault>(fault);
        Action enterAsGuest = () => _accountClient.EnterAsGuest();

        Exception? exception = Record.Exception(enterAsGuest);

        var rejected = exception as GuestEntryRejectedException;
        Assert.Equal(RetryAfterMinutes, rejected?.RetryAfterMinutes);
    }

    [Fact]
    public void LogIn_RegisteredSession_DoesNotMarkTheSessionAsGuest()
    {
        _service.Session = CreateSession(RegisteredNickname, isGuest: false);
        var credentials = new LoginCredentials(Identifier, Password);

        LoggedInSession session = _accountClient.LogIn(credentials);

        Assert.False(session.IsGuest);
    }

    private static PlayerSession CreateSession(string nickname, bool isGuest)
    {
        var session = new PlayerSession
        {
            Token = SessionToken,
            Nickname = nickname,
            PreferredLanguage = DefaultLanguage,
            IsGuest = isGuest,
        };
        return session;
    }
}
