using System;
using System.ServiceModel;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Registrations;
using Bastion.Client.Tests.Fakes;
using Bastion.Contracts.Registrations;
using Xunit;
using ClientCodeDelivery = Bastion.Client.Networking.Registrations.VerificationCodeDelivery;
using ContractCodeDelivery = Bastion.Contracts.Registrations.VerificationCodeDelivery;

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

    private static readonly DateOnly _birthDate = new DateOnly(2010, 6, 15);
    private static readonly TimeSpan _retryDelay = TimeSpan.FromSeconds(RetryAfterSeconds);

    private readonly FakeRegistrationService _service = new FakeRegistrationService();
    private readonly RegistrationClient _registrationClient;

    public TestRegistrationClient()
    {
        var channel = new FakeServiceChannel<IRegistrationService>(_service);
        _registrationClient = new RegistrationClient(channel);
    }

    [Fact]
    public void Register_ServerSentCode_ReturnsSent()
    {
        _service.Delivery = ContractCodeDelivery.Sent;
        AccountRegistration registration = CreateRegistration();

        ClientCodeDelivery delivery = _registrationClient.Register(registration);

        Assert.Equal(ClientCodeDelivery.Sent, delivery);
    }

    [Fact]
    public void Register_AnyRegistration_SendsDeviceFingerprint()
    {
        AccountRegistration registration = CreateRegistration();
        string expectedFingerprint = DeviceIdentity.GetFingerprint();

        _registrationClient.Register(registration);

        Assert.Equal(expectedFingerprint, _service.LastDevice?.DeviceFingerprint);
    }

    [Fact]
    public void Register_NicknameInUseFault_ThrowsNicknameInUse()
    {
        var fault = new RegistrationRejectedFault { Reason = RegistrationRejectionReason.NicknameInUse };
        _service.Failure = new FaultException<RegistrationRejectedFault>(fault);
        AccountRegistration registration = CreateRegistration();
        Action register = () => _registrationClient.Register(registration);

        Exception? exception = Record.Exception(register);

        var rejected = exception as RegistrationRejectedException;
        Assert.Equal(RegistrationProblem.NicknameInUse, rejected?.Rejection.Problem);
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

        Assert.Equal(EnteredCode, _service.LastCode);
    }

    [Fact]
    public void VerifyEmail_ExpiredFault_ThrowsExpired()
    {
        var fault = new EmailVerificationRejectedFault { Reason = EmailVerificationRejectionReason.Expired };
        _service.Failure = new FaultException<EmailVerificationRejectedFault>(fault);
        Action verifyEmail = () => _registrationClient.VerifyEmail(Email, EnteredCode);

        Exception? exception = Record.Exception(verifyEmail);

        var rejected = exception as EmailVerificationRejectedException;
        Assert.Equal(EmailVerificationRejection.Expired, rejected?.Rejection);
    }

    [Fact]
    public void ResendVerificationCode_ServerCouldNotSend_ReturnsNotSent()
    {
        _service.Delivery = ContractCodeDelivery.NotSent;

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
}
