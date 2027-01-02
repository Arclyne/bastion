using System;
using System.ServiceModel;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Accounts.Login;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Tests.Fakes;
using Bastion.Contracts.Accounts;
using Bastion.Contracts.Accounts.Login;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;
using ContractEmailCodeNotSentReason = Bastion.Contracts.Accounts.EmailCodeNotSentReason;
using SessionSummary = (string Token, string Nickname, string PreferredLanguage);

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
    private const int LockMinutes = 15;
    private const string VerificationToken = "verification-token";
    private const string AuthenticatorCode = "123456";
    private const RestrictionReason UnknownRestriction = (RestrictionReason)99;
    private const LoginCodeRejectionReason UnknownLoginCodeReason = (LoginCodeRejectionReason)99;
    private const string EmailCode = "482913";
    private const string MinimumVersion = "0.2.0";
    private const int RetryAfterSeconds = 37;
    private const ContractEmailCodeNotSentReason UnknownNotSentReason = (ContractEmailCodeNotSentReason)99;

    private static readonly LoginCredentials _credentials = new(Identifier, Password);
    private static readonly DateTime _verificationExpiry = new(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _suspensionEnd = new(2026, 12, 16, 18, 0, 0, DateTimeKind.Utc);
    private static readonly PendingVerification _pendingVerification =
        new(VerificationToken, _verificationExpiry);

    private readonly IAccountService _service = Substitute.For<IAccountService>();
    private readonly AccountClient _accountClient;

    public TestAccountClient()
    {
        AnswerWithSession(CreateSession(RegisteredNickname, isGuest: false));
        var channel = new FakeServiceChannel<IAccountService>(_service);
        _accountClient = new AccountClient(channel);
    }

    public static TheoryData<RestrictionReason> RestrictionReasons =>
        EnumTheoryData.ListAllValues<RestrictionReason>();

    public static TheoryData<LoginCodeRejectionReason> LoginCodeRejectionReasons =>
        EnumTheoryData.ListAllValues<LoginCodeRejectionReason>();

    public static TheoryData<ContractEmailCodeNotSentReason> NotSentReasons =>
        EnumTheoryData.ListAllValues<ContractEmailCodeNotSentReason>();

    [Theory]
    [MemberData(nameof(RestrictionReasons))]
    public void LogIn_RestrictedFault_ThrowsSameRestriction(RestrictionReason reason)
    {
        var fault = new AccountRestrictedFault { Reason = reason };
        _service.LogIn(default, default).ThrowsForAnyArgs(new FaultException<AccountRestrictedFault>(fault));
        Action logIn = () => _accountClient.LogIn(_credentials);

        Exception? exception = Record.Exception(logIn);

        var rejected = exception as AccountRestrictedException;
        Assert.Equal(reason.ToString(), rejected?.Restriction.ToString());
    }

    [Fact]
    public void LogIn_UnknownRestrictionReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new AccountRestrictedFault { Reason = UnknownRestriction };
        _service.LogIn(default, default).ThrowsForAnyArgs(new FaultException<AccountRestrictedFault>(fault));

        Action logIn = () => _accountClient.LogIn(_credentials);

        Assert.Throws<ArgumentOutOfRangeException>(logIn);
    }

    [Fact]
    public void LogIn_RestrictedFault_KeepsLockMinutes()
    {
        var fault = new AccountRestrictedFault { Reason = RestrictionReason.Locked, LockMinutes = LockMinutes };
        _service.LogIn(default, default).ThrowsForAnyArgs(new FaultException<AccountRestrictedFault>(fault));
        Action logIn = () => _accountClient.LogIn(_credentials);

        Exception? exception = Record.Exception(logIn);

        var restricted = exception as AccountRestrictedException;
        Assert.Equal(LockMinutes, restricted?.LockMinutes);
    }

    [Fact]
    public void LogIn_RestrictedFault_KeepsTheSuspensionEnd()
    {
        var fault = new AccountRestrictedFault
        {
            Reason = RestrictionReason.Suspended,
            SuspendedUntil = _suspensionEnd,
        };
        _service.LogIn(default, default).ThrowsForAnyArgs(new FaultException<AccountRestrictedFault>(fault));
        Action logIn = () => _accountClient.LogIn(_credentials);

        Exception? exception = Record.Exception(logIn);

        var restricted = exception as AccountRestrictedException;
        Assert.Equal(_suspensionEnd, restricted?.SuspendedUntil);
    }

    [Fact]
    public void LogIn_OutdatedClientFault_KeepsTheMinimumVersion()
    {
        var fault = new OutdatedClientFault { MinimumVersion = MinimumVersion };
        _service.LogIn(default, default).ThrowsForAnyArgs(new FaultException<OutdatedClientFault>(fault));
        Action logIn = () => _accountClient.LogIn(_credentials);

        Exception? exception = Record.Exception(logIn);

        var outdated = exception as OutdatedClientException;
        Assert.Equal(MinimumVersion, outdated?.MinimumVersion);
    }

    [Fact]
    public void LogIn_OutdatedClientFaultWithoutVersion_KeepsItEmpty()
    {
        var fault = new OutdatedClientFault();
        _service.LogIn(default, default).ThrowsForAnyArgs(new FaultException<OutdatedClientFault>(fault));
        Action logIn = () => _accountClient.LogIn(_credentials);

        Exception? exception = Record.Exception(logIn);

        var outdated = exception as OutdatedClientException;
        Assert.Equal(string.Empty, outdated?.MinimumVersion);
    }

    [Fact]
    public void EnterAsGuest_OutdatedClientFault_ThrowsOutdatedClientException()
    {
        var fault = new OutdatedClientFault { MinimumVersion = MinimumVersion };
        _service.EnterAsGuest(default).ThrowsForAnyArgs(new FaultException<OutdatedClientFault>(fault));

        Action enterAsGuest = () => _accountClient.EnterAsGuest();

        Assert.Throws<OutdatedClientException>(enterAsGuest);
    }

    [Fact]
    public void LogIn_NullCredentials_ThrowsArgumentNullException()
    {
        Action logIn = () => _accountClient.LogIn(null!);

        Assert.Throws<ArgumentNullException>("credentials", logIn);
    }

    [Fact]
    public void LogIn_AnyCredentials_SendsIdentifierAndPassword()
    {
        _accountClient.LogIn(_credentials);

        _service.Received(1).LogIn(
            Arg.Is<PlayerCredentials>(sent => sent.Identifier == Identifier && sent.Password == Password),
            Arg.Any<ClientDevice>());
    }

    [Fact]
    public void LogIn_AnyCall_SendsTheClientDevice()
    {
        _accountClient.LogIn(_credentials);

        _service.Received(1).LogIn(
            Arg.Any<PlayerCredentials>(),
            Arg.Is<ClientDevice>(device => IsExpectedDevice(device)));
    }

    [Fact]
    public void LogIn_RegisteredSession_ReturnsTokenNicknameAndLanguage()
    {
        AnswerWithSession(CreateSession(RegisteredNickname, isGuest: false));
        SessionSummary expectedSession = (SessionToken, RegisteredNickname, DefaultLanguage);

        LoggedInSession session = _accountClient.LogIn(_credentials);

        Assert.Equal(expectedSession, (session.Token, session.Nickname, session.PreferredLanguage));
    }

    [Theory]
    [InlineData(null, RegisteredNickname)]
    [InlineData("", RegisteredNickname)]
    [InlineData(SessionToken, null)]
    [InlineData(SessionToken, "")]
    public void LogIn_IncompleteSession_ThrowsServerErrorException(string? token, string? nickname)
    {
        var incompleteSession = new PlayerSession
        {
            Token = token,
            Nickname = nickname,
        };
        AnswerWithSession(incompleteSession);

        Action logIn = () => _accountClient.LogIn(_credentials);

        Assert.Throws<ServerErrorException>(logIn);
    }

    [Fact]
    public void LogIn_SessionWithoutLanguage_ReturnsAnEmptyLanguage()
    {
        var sessionWithoutLanguage = new PlayerSession
        {
            Token = SessionToken,
            Nickname = RegisteredNickname,
        };
        AnswerWithSession(sessionWithoutLanguage);

        LoggedInSession session = _accountClient.LogIn(_credentials);

        Assert.Equal(string.Empty, session.PreferredLanguage);
    }

    [Fact]
    public void LogIn_RegisteredSession_DoesNotMarkTheSessionAsGuest()
    {
        AnswerWithSession(CreateSession(RegisteredNickname, isGuest: false));

        LoggedInSession session = _accountClient.LogIn(_credentials);

        Assert.False(session.IsGuest);
    }

    [Fact]
    public void LogIn_InvalidCredentialsFault_ThrowsInvalidCredentialsException()
    {
        _service.LogIn(default, default)
            .ThrowsForAnyArgs(new FaultException<InvalidCredentialsFault>(new InvalidCredentialsFault()));

        Action logIn = () => _accountClient.LogIn(_credentials);

        Assert.Throws<InvalidCredentialsException>(logIn);
    }

    [Fact]
    public void LogIn_TwoFactorRequiredFault_CarriesThePendingVerification()
    {
        var fault = new TwoFactorRequiredFault
        {
            VerificationToken = VerificationToken,
            ExpiresAt = _verificationExpiry,
        };
        _service.LogIn(default, default).ThrowsForAnyArgs(new FaultException<TwoFactorRequiredFault>(fault));
        Action logIn = () => _accountClient.LogIn(_credentials);

        Exception? exception = Record.Exception(logIn);

        var required = exception as TwoFactorRequiredException;
        Assert.Equal(_pendingVerification, required?.PendingVerification);
    }

    [Fact]
    public void LogIn_TwoFactorRequiredWithoutToken_CarriesAnEmptyToken()
    {
        _service.LogIn(default, default)
            .ThrowsForAnyArgs(new FaultException<TwoFactorRequiredFault>(new TwoFactorRequiredFault()));
        Action logIn = () => _accountClient.LogIn(_credentials);

        Exception? exception = Record.Exception(logIn);

        var required = exception as TwoFactorRequiredException;
        Assert.Equal(string.Empty, required?.PendingVerification.VerificationToken);
    }

    [Fact]
    public void LogIn_UntypedFault_ThrowsServerErrorException()
    {
        _service.LogIn(default, default).ThrowsForAnyArgs(new FaultException());

        Action logIn = () => _accountClient.LogIn(_credentials);

        Assert.Throws<ServerErrorException>(logIn);
    }

    [Fact]
    public void LogIn_LostConnection_ThrowsConnectionLostException()
    {
        _service.LogIn(default, default).ThrowsForAnyArgs(new CommunicationException());

        Action logIn = () => _accountClient.LogIn(_credentials);

        Assert.Throws<ConnectionLostException>(logIn);
    }

    [Fact]
    public void LogIn_TimedOut_ThrowsConnectionLostException()
    {
        _service.LogIn(default, default).ThrowsForAnyArgs(new TimeoutException());

        Action logIn = () => _accountClient.LogIn(_credentials);

        Assert.Throws<ConnectionLostException>(logIn);
    }

    [Theory]
    [MemberData(nameof(LoginCodeRejectionReasons))]
    public void CompleteLogIn_RejectedFault_ThrowsSameRejection(LoginCodeRejectionReason reason)
    {
        var fault = new LoginCodeRejectedFault { Reason = reason };
        _service.CompleteLogIn(default, default).ThrowsForAnyArgs(new FaultException<LoginCodeRejectedFault>(fault));
        Action completeLogIn = () => _accountClient.CompleteLogIn(_pendingVerification, AuthenticatorCode);

        Exception? exception = Record.Exception(completeLogIn);

        var rejected = exception as LoginCodeRejectedException;
        Assert.Equal(reason.ToString(), rejected?.Rejection.ToString());
    }

    [Fact]
    public void CompleteLogIn_UnknownRejectionReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new LoginCodeRejectedFault { Reason = UnknownLoginCodeReason };
        _service.CompleteLogIn(default, default).ThrowsForAnyArgs(new FaultException<LoginCodeRejectedFault>(fault));

        Action completeLogIn = () => _accountClient.CompleteLogIn(_pendingVerification, AuthenticatorCode);

        Assert.Throws<ArgumentOutOfRangeException>(completeLogIn);
    }

    [Fact]
    public void CompleteLogIn_NullPendingVerification_ThrowsArgumentNullException()
    {
        Action completeLogIn = () => _accountClient.CompleteLogIn(null!, AuthenticatorCode);

        Assert.Throws<ArgumentNullException>("pendingVerification", completeLogIn);
    }

    [Fact]
    public void CompleteLogIn_NullAuthenticatorCode_ThrowsArgumentNullException()
    {
        Action completeLogIn = () => _accountClient.CompleteLogIn(_pendingVerification, null!);

        Assert.Throws<ArgumentNullException>("authenticatorCode", completeLogIn);
    }

    [Fact]
    public void CompleteLogIn_AnyCode_SendsVerificationTokenAndCode()
    {
        _accountClient.CompleteLogIn(_pendingVerification, AuthenticatorCode);

        _service.Received(1).CompleteLogIn(
            Arg.Is<AuthenticatorAnswer>(sent =>
                sent.VerificationToken == VerificationToken && sent.AuthenticatorCode == AuthenticatorCode),
            Arg.Any<ClientDevice>());
    }

    [Fact]
    public void CompleteLogIn_AnyCode_SendsTheClientDevice()
    {
        _accountClient.CompleteLogIn(_pendingVerification, AuthenticatorCode);

        _service.Received(1).CompleteLogIn(
            Arg.Any<AuthenticatorAnswer>(),
            Arg.Is<ClientDevice>(device => IsExpectedDevice(device)));
    }

    [Fact]
    public void CompleteLogIn_AcceptedCode_ReturnsTheServerSession()
    {
        AnswerWithSession(CreateSession(RegisteredNickname, isGuest: false));

        LoggedInSession session = _accountClient.CompleteLogIn(_pendingVerification, AuthenticatorCode);

        Assert.Equal(SessionToken, session.Token);
    }

    [Fact]
    public void CompleteLogIn_InvalidVerificationFault_ThrowsInvalidVerificationException()
    {
        _service.CompleteLogIn(default, default)
            .ThrowsForAnyArgs(new FaultException<InvalidVerificationFault>(new InvalidVerificationFault()));

        Action completeLogIn = () => _accountClient.CompleteLogIn(_pendingVerification, AuthenticatorCode);

        Assert.Throws<InvalidVerificationException>(completeLogIn);
    }

    [Fact]
    public void SendLoginEmailCode_NullPendingVerification_ThrowsArgumentNullException()
    {
        Action sendEmailCode = () => _accountClient.SendLoginEmailCode(null!);

        Assert.Throws<ArgumentNullException>("pendingVerification", sendEmailCode);
    }

    [Fact]
    public void SendLoginEmailCode_AnyVerification_SendsTheVerificationToken()
    {
        _accountClient.SendLoginEmailCode(_pendingVerification);

        _service.Received(1).SendLoginEmailCode(VerificationToken, Arg.Any<ClientDevice>());
    }

    [Fact]
    public void SendLoginEmailCode_AnyVerification_SendsTheClientDevice()
    {
        _accountClient.SendLoginEmailCode(_pendingVerification);

        _service.Received(1).SendLoginEmailCode(
            Arg.Any<string>(),
            Arg.Is<ClientDevice>(device => IsExpectedDevice(device)));
    }

    [Theory]
    [MemberData(nameof(NotSentReasons))]
    public void SendLoginEmailCode_NotSentFault_ThrowsSameReason(ContractEmailCodeNotSentReason reason)
    {
        ThrowNotSentOnLogin(reason);
        Action sendEmailCode = () => _accountClient.SendLoginEmailCode(_pendingVerification);

        Exception? exception = Record.Exception(sendEmailCode);

        var notSent = exception as EmailCodeNotSentException;
        Assert.Equal(reason.ToString(), notSent?.Reason.ToString());
    }

    [Fact]
    public void SendLoginEmailCode_NotSentFault_KeepsTheWait()
    {
        ThrowNotSentOnLogin(ContractEmailCodeNotSentReason.TooSoon);
        Action sendEmailCode = () => _accountClient.SendLoginEmailCode(_pendingVerification);

        Exception? exception = Record.Exception(sendEmailCode);

        var notSent = exception as EmailCodeNotSentException;
        Assert.Equal(TimeSpan.FromSeconds(RetryAfterSeconds), notSent?.RetryDelay);
    }

    [Fact]
    public void SendLoginEmailCode_UnknownNotSentReason_ThrowsArgumentOutOfRangeException()
    {
        ThrowNotSentOnLogin(UnknownNotSentReason);

        Action sendEmailCode = () => _accountClient.SendLoginEmailCode(_pendingVerification);

        Assert.Throws<ArgumentOutOfRangeException>(sendEmailCode);
    }

    [Fact]
    public void SendLoginEmailCode_InvalidVerificationFault_ThrowsInvalidVerificationException()
    {
        _service.WhenForAnyArgs(service => service.SendLoginEmailCode(default, default))
            .Throw(new FaultException<InvalidVerificationFault>(new InvalidVerificationFault()));

        Action sendEmailCode = () => _accountClient.SendLoginEmailCode(_pendingVerification);

        Assert.Throws<InvalidVerificationException>(sendEmailCode);
    }

    [Fact]
    public void SendLoginEmailCode_LostConnection_ThrowsConnectionLostException()
    {
        _service.WhenForAnyArgs(service => service.SendLoginEmailCode(default, default))
            .Throw(new CommunicationException());

        Action sendEmailCode = () => _accountClient.SendLoginEmailCode(_pendingVerification);

        Assert.Throws<ConnectionLostException>(sendEmailCode);
    }

    [Fact]
    public void CompleteLogInWithEmailCode_NullPendingVerification_ThrowsArgumentNullException()
    {
        Action completeLogIn = () => _accountClient.CompleteLogInWithEmailCode(null!, EmailCode);

        Assert.Throws<ArgumentNullException>("pendingVerification", completeLogIn);
    }

    [Fact]
    public void CompleteLogInWithEmailCode_NullEmailCode_ThrowsArgumentNullException()
    {
        Action completeLogIn = () => _accountClient.CompleteLogInWithEmailCode(_pendingVerification, null!);

        Assert.Throws<ArgumentNullException>("emailCode", completeLogIn);
    }

    [Fact]
    public void CompleteLogInWithEmailCode_AnyCode_SendsVerificationTokenAndCode()
    {
        _accountClient.CompleteLogInWithEmailCode(_pendingVerification, EmailCode);

        _service.Received(1).CompleteLogInWithEmailCode(
            Arg.Is<EmailCodeAnswer>(sent => sent.VerificationToken == VerificationToken && sent.EmailCode == EmailCode),
            Arg.Any<ClientDevice>());
    }

    [Fact]
    public void CompleteLogInWithEmailCode_AnyCode_SendsTheClientDevice()
    {
        _accountClient.CompleteLogInWithEmailCode(_pendingVerification, EmailCode);

        _service.Received(1).CompleteLogInWithEmailCode(
            Arg.Any<EmailCodeAnswer>(),
            Arg.Is<ClientDevice>(device => IsExpectedDevice(device)));
    }

    [Fact]
    public void CompleteLogInWithEmailCode_AcceptedCode_ReturnsTheServerSession()
    {
        AnswerWithSession(CreateSession(RegisteredNickname, isGuest: false));

        LoggedInSession session = _accountClient.CompleteLogInWithEmailCode(_pendingVerification, EmailCode);

        Assert.Equal(SessionToken, session.Token);
    }

    [Theory]
    [MemberData(nameof(LoginCodeRejectionReasons))]
    public void CompleteLogInWithEmailCode_RejectedFault_ThrowsSameRejection(LoginCodeRejectionReason reason)
    {
        var fault = new LoginCodeRejectedFault { Reason = reason };
        _service.CompleteLogInWithEmailCode(default, default)
            .ThrowsForAnyArgs(new FaultException<LoginCodeRejectedFault>(fault));
        Action completeLogIn = () => _accountClient.CompleteLogInWithEmailCode(_pendingVerification, EmailCode);

        Exception? exception = Record.Exception(completeLogIn);

        var rejected = exception as LoginCodeRejectedException;
        Assert.Equal(reason.ToString(), rejected?.Rejection.ToString());
    }

    [Fact]
    public void CompleteLogInWithEmailCode_InvalidVerificationFault_ThrowsInvalidVerificationException()
    {
        _service.CompleteLogInWithEmailCode(default, default)
            .ThrowsForAnyArgs(new FaultException<InvalidVerificationFault>(new InvalidVerificationFault()));

        Action completeLogIn = () => _accountClient.CompleteLogInWithEmailCode(_pendingVerification, EmailCode);

        Assert.Throws<InvalidVerificationException>(completeLogIn);
    }

    [Fact]
    public void CompleteLogInWithEmailCode_LostConnection_ThrowsConnectionLostException()
    {
        _service.CompleteLogInWithEmailCode(default, default).ThrowsForAnyArgs(new CommunicationException());

        Action completeLogIn = () => _accountClient.CompleteLogInWithEmailCode(_pendingVerification, EmailCode);

        Assert.Throws<ConnectionLostException>(completeLogIn);
    }

    [Fact]
    public void AbandonLogIn_LostConnection_ThrowsConnectionLostException()
    {
        _service.WhenForAnyArgs(service => service.AbandonLogIn(default, default))
            .Throw(new CommunicationException());

        Action abandonLogIn = () => _accountClient.AbandonLogIn(_pendingVerification);

        Assert.Throws<ConnectionLostException>(abandonLogIn);
    }

    [Fact]
    public void AbandonLogIn_NullPendingVerification_ThrowsArgumentNullException()
    {
        Action abandonLogIn = () => _accountClient.AbandonLogIn(null!);

        Assert.Throws<ArgumentNullException>("pendingVerification", abandonLogIn);
    }

    [Fact]
    public void AbandonLogIn_AnyVerification_SendsTheVerificationToken()
    {
        _accountClient.AbandonLogIn(_pendingVerification);

        _service.Received(1).AbandonLogIn(VerificationToken, Arg.Any<ClientDevice>());
    }

    [Fact]
    public void AbandonLogIn_AnyVerification_SendsTheClientDevice()
    {
        _accountClient.AbandonLogIn(_pendingVerification);

        _service.Received(1).AbandonLogIn(Arg.Any<string>(), Arg.Is<ClientDevice>(device => IsExpectedDevice(device)));
    }

    [Fact]
    public void EnterAsGuest_GuestSession_MarksTheSessionAsGuest()
    {
        AnswerWithSession(CreateSession(GuestNickname, isGuest: true));

        LoggedInSession session = _accountClient.EnterAsGuest();

        Assert.True(session.IsGuest);
    }

    [Fact]
    public void EnterAsGuest_GuestSession_KeepsTheGuestNickname()
    {
        AnswerWithSession(CreateSession(GuestNickname, isGuest: true));

        LoggedInSession session = _accountClient.EnterAsGuest();

        Assert.Equal(GuestNickname, session.Nickname);
    }

    [Fact]
    public void EnterAsGuest_AnyCall_SendsTheClientDevice()
    {
        AnswerWithSession(CreateSession(GuestNickname, isGuest: true));

        _accountClient.EnterAsGuest();

        _service.Received(1).EnterAsGuest(Arg.Is<ClientDevice>(device => IsExpectedDevice(device)));
    }

    [Fact]
    public void EnterAsGuest_AddressLimitFault_ThrowsGuestEntryRejectedException()
    {
        var fault = new GuestEntryRejectedFault { RetryAfterMinutes = RetryAfterMinutes };
        _service.EnterAsGuest(default).ThrowsForAnyArgs(new FaultException<GuestEntryRejectedFault>(fault));
        Action enterAsGuest = () => _accountClient.EnterAsGuest();

        Exception? exception = Record.Exception(enterAsGuest);

        var rejected = exception as GuestEntryRejectedException;
        Assert.Equal(RetryAfterMinutes, rejected?.RetryAfterMinutes);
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

    private static bool IsExpectedDevice(ClientDevice device)
    {
        string fingerprint = DeviceIdentity.GetFingerprint();
        string clientVersion = DeviceIdentity.GetClientVersion();
        return device.DeviceFingerprint == fingerprint && device.ClientVersion == clientVersion;
    }

    private void AnswerWithSession(PlayerSession session)
    {
        _service.LogIn(default, default).ReturnsForAnyArgs(session);
        _service.CompleteLogIn(default, default).ReturnsForAnyArgs(session);
        _service.EnterAsGuest(default).ReturnsForAnyArgs(session);
        _service.CompleteLogInWithEmailCode(default, default).ReturnsForAnyArgs(session);
    }

    private void ThrowNotSentOnLogin(ContractEmailCodeNotSentReason reason)
    {
        var fault = new EmailCodeNotSentFault { Reason = reason, RetryAfterSeconds = RetryAfterSeconds };
        _service.WhenForAnyArgs(service => service.SendLoginEmailCode(default, default))
            .Throw(new FaultException<EmailCodeNotSentFault>(fault));
    }
}
