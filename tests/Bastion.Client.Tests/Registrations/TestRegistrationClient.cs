using System;
using System.ServiceModel;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Registrations;
using Bastion.Client.Tests.Fakes;
using Bastion.Contracts.Accounts;
using Bastion.Contracts.Registrations;
using Xunit;
using ClientCodeDelivery = Bastion.Client.Networking.Registrations.VerificationCodeDelivery;
using ContractCodeDelivery = Bastion.Contracts.Registrations.VerificationCodeDelivery;
using DeviceSummary = (string? DeviceFingerprint, string? ClientVersion);

namespace Bastion.Client.Tests.Registrations;

public sealed class TestRegistrationClient
{
    private const string Nickname = "marta_muros";
    private const string Email = "marta@example.com";
    private const string Password = "High-Tower9";
    private const string SpanishLanguage = "es-MX";
    private const string TermsVersion = "2026.1";
    private const string EnteredCode = "482913";
    private const int RetryAfterSeconds = 180;
    private const RegistrationRejectionReason UnknownRegistrationReason = (RegistrationRejectionReason)99;
    private const EmailVerificationRejectionReason UnknownVerificationReason = (EmailVerificationRejectionReason)99;

    private static readonly DateOnly _birthDate = new(2010, 6, 15);
    private static readonly TimeSpan _retryDelay = TimeSpan.FromSeconds(RetryAfterSeconds);

    private readonly FakeRegistrationService _service = new();
    private readonly RegistrationClient _registrationClient;

    public TestRegistrationClient()
    {
        var channel = new FakeServiceChannel<IRegistrationService>(_service);
        _registrationClient = new RegistrationClient(channel);
    }

    public static TheoryData<RegistrationRejectionReason> RegistrationRejectionReasons =>
        EnumTheoryData.ListAllValues<RegistrationRejectionReason>();

    public static TheoryData<EmailVerificationRejectionReason> EmailVerificationRejectionReasons =>
        EnumTheoryData.ListAllValues<EmailVerificationRejectionReason>();

    [Theory]
    [MemberData(nameof(RegistrationRejectionReasons))]
    public void Register_RejectedFault_ThrowsSameProblem(RegistrationRejectionReason reason)
    {
        var fault = new RegistrationRejectedFault { Reason = reason };
        _service.Failure = new FaultException<RegistrationRejectedFault>(fault);
        AccountRegistration registration = CreateRegistration();
        Action register = () => _registrationClient.Register(registration);

        Exception? exception = Record.Exception(register);

        var rejected = exception as RegistrationRejectedException;
        Assert.Equal(reason.ToString(), rejected?.Rejection.Problem.ToString());
    }

    [Fact]
    public void Register_UnknownRejectionReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new RegistrationRejectedFault { Reason = UnknownRegistrationReason };
        _service.Failure = new FaultException<RegistrationRejectedFault>(fault);
        AccountRegistration registration = CreateRegistration();

        Action register = () => _registrationClient.Register(registration);

        Assert.Throws<ArgumentOutOfRangeException>(register);
    }

    [Theory]
    [MemberData(nameof(EmailVerificationRejectionReasons))]
    public void VerifyEmail_RejectedFault_ThrowsSameRejection(EmailVerificationRejectionReason reason)
    {
        var fault = new EmailVerificationRejectedFault { Reason = reason };
        _service.Failure = new FaultException<EmailVerificationRejectedFault>(fault);
        Action verifyEmail = () => _registrationClient.VerifyEmail(Email, EnteredCode);

        Exception? exception = Record.Exception(verifyEmail);

        var rejected = exception as EmailVerificationRejectedException;
        Assert.Equal(reason.ToString(), rejected?.Rejection.ToString());
    }

    [Fact]
    public void VerifyEmail_UnknownRejectionReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new EmailVerificationRejectedFault { Reason = UnknownVerificationReason };
        _service.Failure = new FaultException<EmailVerificationRejectedFault>(fault);

        Action verifyEmail = () => _registrationClient.VerifyEmail(Email, EnteredCode);

        Assert.Throws<ArgumentOutOfRangeException>(verifyEmail);
    }

    [Fact]
    public void Register_ServerSentCode_ReturnsSent()
    {
        _service.DeliveryAnswer = ContractCodeDelivery.Sent;
        AccountRegistration registration = CreateRegistration();

        ClientCodeDelivery delivery = _registrationClient.Register(registration);

        Assert.Equal(ClientCodeDelivery.Sent, delivery);
    }

    [Fact]
    public void Register_AnyRegistration_SendsTheClientDevice()
    {
        AccountRegistration registration = CreateRegistration();

        _registrationClient.Register(registration);

        Assert.Equal(CreateExpectedDevice(), SummarizeReceivedDevice());
    }

    [Fact]
    public void Register_NullRegistration_ThrowsArgumentNullException()
    {
        Action register = () => _registrationClient.Register(null!);

        Assert.Throws<ArgumentNullException>("registration", register);
    }

    [Fact]
    public void Register_AnyRegistration_SendsTheTranslatedForm()
    {
        AccountRegistration registration = CreateRegistration();

        _registrationClient.Register(registration);

        Assert.Equal(Nickname, _service.ReceivedForm?.Nickname);
    }

    [Fact]
    public void Register_LostConnection_ThrowsConnectionLostException()
    {
        _service.Failure = new CommunicationException();
        AccountRegistration registration = CreateRegistration();

        Action register = () => _registrationClient.Register(registration);

        Assert.Throws<ConnectionLostException>(register);
    }

    [Fact]
    public void Register_TimedOut_ThrowsConnectionLostException()
    {
        _service.Failure = new TimeoutException();
        AccountRegistration registration = CreateRegistration();

        Action register = () => _registrationClient.Register(registration);

        Assert.Throws<ConnectionLostException>(register);
    }

    [Fact]
    public void Register_UntypedFault_ThrowsServerErrorException()
    {
        _service.Failure = new FaultException();
        AccountRegistration registration = CreateRegistration();

        Action register = () => _registrationClient.Register(registration);

        Assert.Throws<ServerErrorException>(register);
    }

    [Fact]
    public void VerifyEmail_AnyCode_SendsEnteredCode()
    {
        _registrationClient.VerifyEmail(Email, EnteredCode);

        Assert.Equal(EnteredCode, _service.ReceivedCode);
    }

    [Fact]
    public void VerifyEmail_NullIdentifier_ThrowsArgumentNullException()
    {
        Action verifyEmail = () => _registrationClient.VerifyEmail(null!, EnteredCode);

        Assert.Throws<ArgumentNullException>("identifier", verifyEmail);
    }

    [Fact]
    public void VerifyEmail_NullCode_ThrowsArgumentNullException()
    {
        Action verifyEmail = () => _registrationClient.VerifyEmail(Email, null!);

        Assert.Throws<ArgumentNullException>("code", verifyEmail);
    }

    [Fact]
    public void VerifyEmail_AnyCode_SendsTheIdentifier()
    {
        _registrationClient.VerifyEmail(Email, EnteredCode);

        Assert.Equal(Email, _service.ReceivedIdentifier);
    }

    [Fact]
    public void VerifyEmail_AnyCode_SendsTheClientDevice()
    {
        _registrationClient.VerifyEmail(Email, EnteredCode);

        Assert.Equal(CreateExpectedDevice(), SummarizeReceivedDevice());
    }

    [Fact]
    public void ResendVerificationCode_NullIdentifier_ThrowsArgumentNullException()
    {
        Action resendVerificationCode = () => _registrationClient.ResendVerificationCode(null!);

        Assert.Throws<ArgumentNullException>("identifier", resendVerificationCode);
    }

    [Fact]
    public void ResendVerificationCode_AnyIdentifier_SendsTheIdentifier()
    {
        _registrationClient.ResendVerificationCode(Email);

        Assert.Equal(Email, _service.ReceivedIdentifier);
    }

    [Fact]
    public void ResendVerificationCode_AnyIdentifier_SendsTheClientDevice()
    {
        _registrationClient.ResendVerificationCode(Email);

        Assert.Equal(CreateExpectedDevice(), SummarizeReceivedDevice());
    }

    [Fact]
    public void ResendVerificationCode_ServerSentCode_ReturnsSent()
    {
        _service.DeliveryAnswer = ContractCodeDelivery.Sent;

        ClientCodeDelivery delivery = _registrationClient.ResendVerificationCode(Email);

        Assert.Equal(ClientCodeDelivery.Sent, delivery);
    }

    [Fact]
    public void ResendVerificationCode_ServerCouldNotSend_ReturnsNotSent()
    {
        _service.DeliveryAnswer = ContractCodeDelivery.NotSent;

        ClientCodeDelivery delivery = _registrationClient.ResendVerificationCode(Email);

        Assert.Equal(ClientCodeDelivery.NotSent, delivery);
    }

    [Fact]
    public void ResendVerificationCode_ThrottledFault_ThrowsThreeMinuteRetryDelay()
    {
        var fault = new EmailVerificationResendThrottledFault { RetryAfterSeconds = RetryAfterSeconds };
        _service.Failure = new FaultException<EmailVerificationResendThrottledFault>(fault);
        Action resendVerificationCode = () => _registrationClient.ResendVerificationCode(Email);

        Exception? exception = Record.Exception(resendVerificationCode);

        var throttled = exception as EmailVerificationResendThrottledException;
        Assert.Equal(_retryDelay, throttled?.RetryDelay);
    }

    private static AccountRegistration CreateRegistration()
    {
        return new AccountRegistration
        {
            Nickname = Nickname,
            Email = Email,
            Password = Password,
            BirthDate = _birthDate,
            PreferredLanguage = SpanishLanguage,
            TermsVersion = TermsVersion,
            TermsLanguage = SpanishLanguage,
        };
    }

    private static DeviceSummary CreateExpectedDevice()
    {
        string fingerprint = DeviceIdentity.GetFingerprint();
        string clientVersion = DeviceIdentity.GetClientVersion();
        return (fingerprint, clientVersion);
    }

    private DeviceSummary SummarizeReceivedDevice()
    {
        ClientDevice? device = _service.ReceivedDevice;
        return (device?.DeviceFingerprint, device?.ClientVersion);
    }
}
