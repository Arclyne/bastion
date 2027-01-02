using System;
using System.ServiceModel;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Accounts.TwoFactor;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Tests.Fakes;
using Bastion.Contracts.Accounts;
using Bastion.Contracts.Accounts.TwoFactor;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;
using ContractEmailCodeNotSentReason = Bastion.Contracts.Accounts.EmailCodeNotSentReason;
using SetupSummary = (string SetupUri, string ManualEntryKey, string VerificationToken);

namespace Bastion.Client.Tests.Accounts;

public sealed class TestTwoFactorClient
{
    private const string SessionToken = "session-token";
    private const string Password = "Secret#2026";
    private const string VerificationToken = "verification-token";
    private const string AuthenticatorCode = "123456";
    private const string SetupUri = "otpauth://totp/Bastion:marta_muros";
    private const string ManualEntryKey = "ABCDEFGHIJKLMNOP";
    private const int RemainingAttempts = 2;
    private const TwoFactorRejectionReason UnknownReason = (TwoFactorRejectionReason)99;
    private const string EmailCode = "482913";
    private const int RetryAfterSeconds = 37;

    private static readonly DateTime _verificationExpiry = new(2026, 12, 9, 18, 5, 0, DateTimeKind.Utc);
    private static readonly PendingVerification _pendingVerification =
        new(VerificationToken, _verificationExpiry);

    private readonly ITwoFactorService _service = Substitute.For<ITwoFactorService>();
    private readonly TwoFactorClient _twoFactorClient;

    public TestTwoFactorClient()
    {
        _service.StartEnablingTwoFactor(default, default).ReturnsForAnyArgs(new TwoFactorSetup());
        _service.StartDisablingTwoFactor(default, default).ReturnsForAnyArgs(new IssuedVerification());
        var channel = new FakeServiceChannel<ITwoFactorService>(_service);
        _twoFactorClient = new TwoFactorClient(channel);
    }

    public static TheoryData<TwoFactorRejectionReason> RejectionReasons =>
        EnumTheoryData.ListAllValues<TwoFactorRejectionReason>();

    [Theory]
    [MemberData(nameof(RejectionReasons))]
    public void StartEnablingTwoFactor_RejectedFault_ThrowsSameRejection(TwoFactorRejectionReason reason)
    {
        var fault = new TwoFactorRejectedFault { Reason = reason };
        _service.StartEnablingTwoFactor(default, default)
            .ThrowsForAnyArgs(new FaultException<TwoFactorRejectedFault>(fault));
        Action startEnablingTwoFactor = () => _twoFactorClient.StartEnablingTwoFactor(SessionToken, Password);

        Exception? exception = Record.Exception(startEnablingTwoFactor);

        var rejected = exception as TwoFactorRejectedException;
        Assert.Equal(reason.ToString(), rejected?.Rejection.ToString());
    }

    [Fact]
    public void StartEnablingTwoFactor_UnknownRejectionReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new TwoFactorRejectedFault { Reason = UnknownReason };
        _service.StartEnablingTwoFactor(default, default)
            .ThrowsForAnyArgs(new FaultException<TwoFactorRejectedFault>(fault));

        Action startEnablingTwoFactor = () => _twoFactorClient.StartEnablingTwoFactor(SessionToken, Password);

        Assert.Throws<ArgumentOutOfRangeException>(startEnablingTwoFactor);
    }

    [Fact]
    public void StartEnablingTwoFactor_RejectedFault_KeepsRemainingAttempts()
    {
        var fault = new TwoFactorRejectedFault
        {
            Reason = TwoFactorRejectionReason.WrongPassword,
            RemainingAttempts = RemainingAttempts,
        };
        _service.StartEnablingTwoFactor(default, default)
            .ThrowsForAnyArgs(new FaultException<TwoFactorRejectedFault>(fault));
        Action startEnablingTwoFactor = () => _twoFactorClient.StartEnablingTwoFactor(SessionToken, Password);

        Exception? exception = Record.Exception(startEnablingTwoFactor);

        var rejected = exception as TwoFactorRejectedException;
        Assert.Equal(RemainingAttempts, rejected?.RemainingAttempts);
    }

    [Fact]
    public void StartEnablingTwoFactor_NullSessionToken_ThrowsArgumentNullException()
    {
        Action startEnablingTwoFactor = () => _twoFactorClient.StartEnablingTwoFactor(null!, Password);

        Assert.Throws<ArgumentNullException>("sessionToken", startEnablingTwoFactor);
    }

    [Fact]
    public void StartEnablingTwoFactor_NullPassword_ThrowsArgumentNullException()
    {
        Action startEnablingTwoFactor = () => _twoFactorClient.StartEnablingTwoFactor(SessionToken, null!);

        Assert.Throws<ArgumentNullException>("password", startEnablingTwoFactor);
    }

    [Fact]
    public void StartEnablingTwoFactor_AnyPassword_SendsTokenAndPassword()
    {
        _twoFactorClient.StartEnablingTwoFactor(SessionToken, Password);

        _service.Received(1).StartEnablingTwoFactor(SessionToken, Password);
    }

    [Fact]
    public void StartEnablingTwoFactor_ServerSetup_ReturnsUriAndKey()
    {
        _service.StartEnablingTwoFactor(default, default).ReturnsForAnyArgs(CreateSetup());

        AuthenticatorSetup setup = _twoFactorClient.StartEnablingTwoFactor(SessionToken, Password);

        Assert.Equal((SetupUri, ManualEntryKey), (setup.SetupUri, setup.ManualEntryKey));
    }

    [Fact]
    public void StartEnablingTwoFactor_ServerSetup_ReturnsPendingVerification()
    {
        _service.StartEnablingTwoFactor(default, default).ReturnsForAnyArgs(CreateSetup());

        AuthenticatorSetup setup = _twoFactorClient.StartEnablingTwoFactor(SessionToken, Password);

        Assert.Equal(_pendingVerification, setup.PendingVerification);
    }

    [Fact]
    public void StartEnablingTwoFactor_SetupWithoutTexts_ReturnsEmptyTexts()
    {
        _service.StartEnablingTwoFactor(default, default).ReturnsForAnyArgs(new TwoFactorSetup());
        SetupSummary expectedSetup = (string.Empty, string.Empty, string.Empty);

        AuthenticatorSetup setup = _twoFactorClient.StartEnablingTwoFactor(SessionToken, Password);

        Assert.Equal(expectedSetup, SummarizeSetup(setup));
    }

    [Fact]
    public void CompleteEnablingTwoFactor_NullSessionToken_ThrowsArgumentNullException()
    {
        Action completeEnabling = () => _twoFactorClient.CompleteEnablingTwoFactor(
            null!,
            _pendingVerification,
            AuthenticatorCode);

        Assert.Throws<ArgumentNullException>("sessionToken", completeEnabling);
    }

    [Fact]
    public void CompleteEnablingTwoFactor_NullPendingVerification_ThrowsArgumentNullException()
    {
        Action completeEnabling = () => _twoFactorClient.CompleteEnablingTwoFactor(
            SessionToken,
            null!,
            AuthenticatorCode);

        Assert.Throws<ArgumentNullException>("pendingVerification", completeEnabling);
    }

    [Fact]
    public void CompleteEnablingTwoFactor_NullAuthenticatorCode_ThrowsArgumentNullException()
    {
        Action completeEnabling = () => _twoFactorClient.CompleteEnablingTwoFactor(
            SessionToken,
            _pendingVerification,
            null!);

        Assert.Throws<ArgumentNullException>("authenticatorCode", completeEnabling);
    }

    [Fact]
    public void CompleteEnablingTwoFactor_AnyCode_SendsTokenAndAnswer()
    {
        _twoFactorClient.CompleteEnablingTwoFactor(SessionToken, _pendingVerification, AuthenticatorCode);

        _service.Received(1).CompleteEnablingTwoFactor(
            SessionToken,
            Arg.Is<AuthenticatorAnswer>(answer => IsExpectedAnswer(answer)));
    }

    [Fact]
    public void CompleteEnablingTwoFactor_InvalidVerificationFault_ThrowsInvalidVerificationException()
    {
        _service
            .WhenForAnyArgs(service => service.CompleteEnablingTwoFactor(default, default))
            .Throw(new FaultException<InvalidVerificationFault>(new InvalidVerificationFault()));

        Action completeEnabling = () => _twoFactorClient.CompleteEnablingTwoFactor(
            SessionToken,
            _pendingVerification,
            AuthenticatorCode);

        Assert.Throws<InvalidVerificationException>(completeEnabling);
    }

    [Fact]
    public void AbandonEnablingTwoFactor_NullSessionToken_ThrowsArgumentNullException()
    {
        Action abandonEnabling = () => _twoFactorClient.AbandonEnablingTwoFactor(null!, _pendingVerification);

        Assert.Throws<ArgumentNullException>("sessionToken", abandonEnabling);
    }

    [Fact]
    public void AbandonEnablingTwoFactor_NullPendingVerification_ThrowsArgumentNullException()
    {
        Action abandonEnabling = () => _twoFactorClient.AbandonEnablingTwoFactor(SessionToken, null!);

        Assert.Throws<ArgumentNullException>("pendingVerification", abandonEnabling);
    }

    [Fact]
    public void AbandonEnablingTwoFactor_AnyVerification_SendsBothTokens()
    {
        _twoFactorClient.AbandonEnablingTwoFactor(SessionToken, _pendingVerification);

        _service.Received(1).AbandonEnablingTwoFactor(SessionToken, VerificationToken);
    }

    [Fact]
    public void StartDisablingTwoFactor_NullSessionToken_ThrowsArgumentNullException()
    {
        Action startDisabling = () => _twoFactorClient.StartDisablingTwoFactor(null!, Password);

        Assert.Throws<ArgumentNullException>("sessionToken", startDisabling);
    }

    [Fact]
    public void StartDisablingTwoFactor_NullPassword_ThrowsArgumentNullException()
    {
        Action startDisabling = () => _twoFactorClient.StartDisablingTwoFactor(SessionToken, null!);

        Assert.Throws<ArgumentNullException>("password", startDisabling);
    }

    [Fact]
    public void StartDisablingTwoFactor_AnyPassword_SendsTokenAndPassword()
    {
        _twoFactorClient.StartDisablingTwoFactor(SessionToken, Password);

        _service.Received(1).StartDisablingTwoFactor(SessionToken, Password);
    }

    [Fact]
    public void StartDisablingTwoFactor_ServerVerification_ReturnsPendingVerification()
    {
        _service.StartDisablingTwoFactor(default, default).ReturnsForAnyArgs(new IssuedVerification
        {
            VerificationToken = VerificationToken,
            ExpiresAt = _verificationExpiry,
        });

        PendingVerification verification = _twoFactorClient.StartDisablingTwoFactor(SessionToken, Password);

        Assert.Equal(_pendingVerification, verification);
    }

    [Fact]
    public void StartDisablingTwoFactor_VerificationWithoutToken_ReturnsEmptyToken()
    {
        _service.StartDisablingTwoFactor(default, default).ReturnsForAnyArgs(new IssuedVerification());

        PendingVerification verification = _twoFactorClient.StartDisablingTwoFactor(SessionToken, Password);

        Assert.Equal(string.Empty, verification.VerificationToken);
    }

    [Fact]
    public void CompleteDisablingTwoFactor_NullSessionToken_ThrowsArgumentNullException()
    {
        Action completeDisabling = () => _twoFactorClient.CompleteDisablingTwoFactor(
            null!,
            _pendingVerification,
            AuthenticatorCode);

        Assert.Throws<ArgumentNullException>("sessionToken", completeDisabling);
    }

    [Fact]
    public void CompleteDisablingTwoFactor_NullPendingVerification_ThrowsArgumentNullException()
    {
        Action completeDisabling = () => _twoFactorClient.CompleteDisablingTwoFactor(
            SessionToken,
            null!,
            AuthenticatorCode);

        Assert.Throws<ArgumentNullException>("pendingVerification", completeDisabling);
    }

    [Fact]
    public void CompleteDisablingTwoFactor_NullAuthenticatorCode_ThrowsArgumentNullException()
    {
        Action completeDisabling = () => _twoFactorClient.CompleteDisablingTwoFactor(
            SessionToken,
            _pendingVerification,
            null!);

        Assert.Throws<ArgumentNullException>("authenticatorCode", completeDisabling);
    }

    [Fact]
    public void CompleteDisablingTwoFactor_AnyCode_SendsTokenAndAnswer()
    {
        _twoFactorClient.CompleteDisablingTwoFactor(SessionToken, _pendingVerification, AuthenticatorCode);

        _service.Received(1).CompleteDisablingTwoFactor(
            SessionToken,
            Arg.Is<AuthenticatorAnswer>(answer => IsExpectedAnswer(answer)));
    }

    [Fact]
    public void SendRemovalEmailCode_NullSessionToken_ThrowsArgumentNullException()
    {
        Action sendEmailCode = () => _twoFactorClient.SendRemovalEmailCode(null!, _pendingVerification);

        Assert.Throws<ArgumentNullException>("sessionToken", sendEmailCode);
    }

    [Fact]
    public void SendRemovalEmailCode_NullPendingVerification_ThrowsArgumentNullException()
    {
        Action sendEmailCode = () => _twoFactorClient.SendRemovalEmailCode(SessionToken, null!);

        Assert.Throws<ArgumentNullException>("pendingVerification", sendEmailCode);
    }

    [Fact]
    public void SendRemovalEmailCode_AnyVerification_SendsBothTokens()
    {
        _twoFactorClient.SendRemovalEmailCode(SessionToken, _pendingVerification);

        _service.Received(1).SendRemovalEmailCode(SessionToken, VerificationToken);
    }

    [Fact]
    public void SendRemovalEmailCode_NotSentFault_ThrowsEmailCodeNotSentException()
    {
        var fault = new EmailCodeNotSentFault
        {
            Reason = ContractEmailCodeNotSentReason.TooSoon,
            RetryAfterSeconds = RetryAfterSeconds,
        };
        _service.WhenForAnyArgs(service => service.SendRemovalEmailCode(default, default))
            .Throw(new FaultException<EmailCodeNotSentFault>(fault));
        Action sendEmailCode = () => _twoFactorClient.SendRemovalEmailCode(SessionToken, _pendingVerification);

        Exception? exception = Record.Exception(sendEmailCode);

        var notSent = exception as EmailCodeNotSentException;
        Assert.Equal(TimeSpan.FromSeconds(RetryAfterSeconds), notSent?.RetryDelay);
    }

    [Fact]
    public void SendRemovalEmailCode_LostConnection_ThrowsConnectionLostException()
    {
        _service.WhenForAnyArgs(service => service.SendRemovalEmailCode(default, default))
            .Throw(new CommunicationException());

        Action sendEmailCode = () => _twoFactorClient.SendRemovalEmailCode(SessionToken, _pendingVerification);

        Assert.Throws<ConnectionLostException>(sendEmailCode);
    }

    [Fact]
    public void CompleteDisablingWithEmailCode_NullSessionToken_ThrowsArgumentNullException()
    {
        Action completeDisabling = () => _twoFactorClient.CompleteDisablingWithEmailCode(
            null!,
            _pendingVerification,
            EmailCode);

        Assert.Throws<ArgumentNullException>("sessionToken", completeDisabling);
    }

    [Fact]
    public void CompleteDisablingWithEmailCode_NullPendingVerification_ThrowsArgumentNullException()
    {
        Action completeDisabling = () => _twoFactorClient.CompleteDisablingWithEmailCode(
            SessionToken,
            null!,
            EmailCode);

        Assert.Throws<ArgumentNullException>("pendingVerification", completeDisabling);
    }

    [Fact]
    public void CompleteDisablingWithEmailCode_NullEmailCode_ThrowsArgumentNullException()
    {
        Action completeDisabling = () => _twoFactorClient.CompleteDisablingWithEmailCode(
            SessionToken,
            _pendingVerification,
            null!);

        Assert.Throws<ArgumentNullException>("emailCode", completeDisabling);
    }

    [Fact]
    public void CompleteDisablingWithEmailCode_AnyCode_SendsTokenAndAnswer()
    {
        _twoFactorClient.CompleteDisablingWithEmailCode(SessionToken, _pendingVerification, EmailCode);

        _service.Received(1).CompleteDisablingWithEmailCode(
            SessionToken,
            Arg.Is<EmailCodeAnswer>(answer => IsExpectedEmailAnswer(answer)));
    }

    [Theory]
    [MemberData(nameof(RejectionReasons))]
    public void CompleteDisablingWithEmailCode_RejectedFault_ThrowsSameRejection(TwoFactorRejectionReason reason)
    {
        var fault = new TwoFactorRejectedFault { Reason = reason };
        _service.WhenForAnyArgs(service => service.CompleteDisablingWithEmailCode(default, default))
            .Throw(new FaultException<TwoFactorRejectedFault>(fault));
        Action completeDisabling = () => _twoFactorClient.CompleteDisablingWithEmailCode(
            SessionToken,
            _pendingVerification,
            EmailCode);

        Exception? exception = Record.Exception(completeDisabling);

        var rejected = exception as TwoFactorRejectedException;
        Assert.Equal(reason.ToString(), rejected?.Rejection.ToString());
    }

    [Fact]
    public void CompleteDisablingWithEmailCode_InvalidVerificationFault_ThrowsInvalidVerificationException()
    {
        _service
            .WhenForAnyArgs(service => service.CompleteDisablingWithEmailCode(default, default))
            .Throw(new FaultException<InvalidVerificationFault>(new InvalidVerificationFault()));

        Action completeDisabling = () => _twoFactorClient.CompleteDisablingWithEmailCode(
            SessionToken,
            _pendingVerification,
            EmailCode);

        Assert.Throws<InvalidVerificationException>(completeDisabling);
    }

    [Fact]
    public void CompleteDisablingWithEmailCode_LostConnection_ThrowsConnectionLostException()
    {
        _service.WhenForAnyArgs(service => service.CompleteDisablingWithEmailCode(default, default))
            .Throw(new CommunicationException());

        Action completeDisabling = () => _twoFactorClient.CompleteDisablingWithEmailCode(
            SessionToken,
            _pendingVerification,
            EmailCode);

        Assert.Throws<ConnectionLostException>(completeDisabling);
    }

    [Fact]
    public void AbandonDisablingTwoFactor_NullSessionToken_ThrowsArgumentNullException()
    {
        Action abandonDisabling = () => _twoFactorClient.AbandonDisablingTwoFactor(null!, _pendingVerification);

        Assert.Throws<ArgumentNullException>("sessionToken", abandonDisabling);
    }

    [Fact]
    public void AbandonDisablingTwoFactor_NullPendingVerification_ThrowsArgumentNullException()
    {
        Action abandonDisabling = () => _twoFactorClient.AbandonDisablingTwoFactor(SessionToken, null!);

        Assert.Throws<ArgumentNullException>("pendingVerification", abandonDisabling);
    }

    [Fact]
    public void AbandonDisablingTwoFactor_AnyVerification_SendsBothTokens()
    {
        _twoFactorClient.AbandonDisablingTwoFactor(SessionToken, _pendingVerification);

        _service.Received(1).AbandonDisablingTwoFactor(SessionToken, VerificationToken);
    }

    [Fact]
    public void IsTwoFactorEnabled_NullSessionToken_ThrowsArgumentNullException()
    {
        Action isTwoFactorEnabled = () => _twoFactorClient.IsTwoFactorEnabled(null!);

        Assert.Throws<ArgumentNullException>("sessionToken", isTwoFactorEnabled);
    }

    [Fact]
    public void IsTwoFactorEnabled_AnyToken_SendsTheSessionToken()
    {
        _twoFactorClient.IsTwoFactorEnabled(SessionToken);

        _service.Received(1).IsTwoFactorEnabled(SessionToken);
    }

    [Fact]
    public void IsTwoFactorEnabled_EnabledOnServer_ReturnsTrue()
    {
        _service.IsTwoFactorEnabled(default).ReturnsForAnyArgs(true);

        bool isEnabled = _twoFactorClient.IsTwoFactorEnabled(SessionToken);

        Assert.True(isEnabled);
    }

    [Fact]
    public void IsTwoFactorEnabled_LostConnection_ThrowsConnectionLostException()
    {
        _service.IsTwoFactorEnabled(default).ThrowsForAnyArgs(new CommunicationException());

        Action isTwoFactorEnabled = () => _twoFactorClient.IsTwoFactorEnabled(SessionToken);

        Assert.Throws<ConnectionLostException>(isTwoFactorEnabled);
    }

    [Fact]
    public void IsTwoFactorEnabled_TimedOut_ThrowsConnectionLostException()
    {
        _service.IsTwoFactorEnabled(default).ThrowsForAnyArgs(new TimeoutException());

        Action isTwoFactorEnabled = () => _twoFactorClient.IsTwoFactorEnabled(SessionToken);

        Assert.Throws<ConnectionLostException>(isTwoFactorEnabled);
    }

    private static TwoFactorSetup CreateSetup()
    {
        var setup = new TwoFactorSetup
        {
            SetupUri = SetupUri,
            ManualEntryKey = ManualEntryKey,
            VerificationToken = VerificationToken,
            ExpiresAt = _verificationExpiry,
        };
        return setup;
    }

    private static SetupSummary SummarizeSetup(AuthenticatorSetup setup)
    {
        string verificationToken = setup.PendingVerification.VerificationToken;
        return (setup.SetupUri, setup.ManualEntryKey, verificationToken);
    }

    private static bool IsExpectedEmailAnswer(EmailCodeAnswer answer)
    {
        return answer.VerificationToken == VerificationToken && answer.EmailCode == EmailCode;
    }

    private static bool IsExpectedAnswer(AuthenticatorAnswer answer)
    {
        return answer.VerificationToken == VerificationToken && answer.AuthenticatorCode == AuthenticatorCode;
    }
}
