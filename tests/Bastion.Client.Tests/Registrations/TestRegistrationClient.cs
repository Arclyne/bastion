using System;
using System.ServiceModel;
using Bastion.Client.Networking.Accounts.Login;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Registrations;
using Bastion.Client.Tests.Fakes;
using Bastion.Contracts.Accounts.Login;
using Bastion.Contracts.Registrations;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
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
    private const string MinimumVersion = "0.2.0";
    private const int RetryAfterSeconds = 180;
    private const RegistrationRejectionReason UnknownRegistrationReason = (RegistrationRejectionReason)99;
    private const EmailVerificationRejectionReason UnknownVerificationReason = (EmailVerificationRejectionReason)99;

    private static readonly DateOnly _birthDate = new(2010, 6, 15);
    private static readonly TimeSpan _retryDelay = TimeSpan.FromSeconds(RetryAfterSeconds);

    private readonly IRegistrationService _service = Substitute.For<IRegistrationService>();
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

    [Fact]
    public void CheckNickname_Nickname_SendsSameNickname()
    {
        _service.CheckNickname(default).ReturnsForAnyArgs(new NicknameCheckResult());

        _registrationClient.CheckNickname(Nickname);

        _service.Received(1).CheckNickname(Nickname);
    }

    [Fact]
    public void CheckNickname_NullNickname_ThrowsArgumentNullException()
    {
        Action checkNickname = () => _registrationClient.CheckNickname(null!);

        Assert.Throws<ArgumentNullException>("nickname", checkNickname);
    }

    [Fact]
    public void CheckNickname_LostConnection_ThrowsConnectionLostException()
    {
        _service.CheckNickname(default).ThrowsForAnyArgs(new CommunicationException());

        Action checkNickname = () => _registrationClient.CheckNickname(Nickname);

        Assert.Throws<ConnectionLostException>(checkNickname);
    }

    [Theory]
    [MemberData(nameof(RegistrationRejectionReasons))]
    public void Register_RejectedFault_ThrowsSameProblem(RegistrationRejectionReason reason)
    {
        var fault = new RegistrationRejectedFault { Reason = reason };
        _service.Register(default, default).ThrowsForAnyArgs(new FaultException<RegistrationRejectedFault>(fault));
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
        _service.Register(default, default).ThrowsForAnyArgs(new FaultException<RegistrationRejectedFault>(fault));
        AccountRegistration registration = CreateRegistration();

        Action register = () => _registrationClient.Register(registration);

        Assert.Throws<ArgumentOutOfRangeException>(register);
    }

    [Theory]
    [MemberData(nameof(EmailVerificationRejectionReasons))]
    public void VerifyEmail_RejectedFault_ThrowsSameRejection(EmailVerificationRejectionReason reason)
    {
        var fault = new EmailVerificationRejectedFault { Reason = reason };
        _service
            .WhenForAnyArgs(service => service.VerifyEmail(default, default, default))
            .Throw(new FaultException<EmailVerificationRejectedFault>(fault));
        Action verifyEmail = () => _registrationClient.VerifyEmail(Email, EnteredCode);

        Exception? exception = Record.Exception(verifyEmail);

        var rejected = exception as EmailVerificationRejectedException;
        Assert.Equal(reason.ToString(), rejected?.Rejection.ToString());
    }

    [Fact]
    public void VerifyEmail_UnknownRejectionReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new EmailVerificationRejectedFault { Reason = UnknownVerificationReason };
        _service
            .WhenForAnyArgs(service => service.VerifyEmail(default, default, default))
            .Throw(new FaultException<EmailVerificationRejectedFault>(fault));

        Action verifyEmail = () => _registrationClient.VerifyEmail(Email, EnteredCode);

        Assert.Throws<ArgumentOutOfRangeException>(verifyEmail);
    }

    [Fact]
    public void Register_ServerSentCode_ReturnsSent()
    {
        _service.Register(default, default).ReturnsForAnyArgs(ContractCodeDelivery.Sent);
        AccountRegistration registration = CreateRegistration();

        ClientCodeDelivery delivery = _registrationClient.Register(registration);

        Assert.Equal(ClientCodeDelivery.Sent, delivery);
    }

    [Fact]
    public void Register_AnyRegistration_SendsTheClientDevice()
    {
        AccountRegistration registration = CreateRegistration();

        _registrationClient.Register(registration);

        _service.Received(1).Register(
            Arg.Any<RegistrationForm>(),
            Arg.Is<ClientDevice>(device => IsExpectedDevice(device)));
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

        _service.Received(1).Register(
            Arg.Is<RegistrationForm>(form => form.Nickname == Nickname),
            Arg.Any<ClientDevice>());
    }

    [Fact]
    public void Register_LostConnection_ThrowsConnectionLostException()
    {
        _service.Register(default, default).ThrowsForAnyArgs(new CommunicationException());
        AccountRegistration registration = CreateRegistration();

        Action register = () => _registrationClient.Register(registration);

        Assert.Throws<ConnectionLostException>(register);
    }

    [Fact]
    public void Register_TimedOut_ThrowsConnectionLostException()
    {
        _service.Register(default, default).ThrowsForAnyArgs(new TimeoutException());
        AccountRegistration registration = CreateRegistration();

        Action register = () => _registrationClient.Register(registration);

        Assert.Throws<ConnectionLostException>(register);
    }

    [Fact]
    public void Register_OutdatedClientFault_KeepsTheMinimumVersion()
    {
        var fault = new OutdatedClientFault { MinimumVersion = MinimumVersion };
        _service.Register(default, default).ThrowsForAnyArgs(new FaultException<OutdatedClientFault>(fault));
        AccountRegistration registration = CreateRegistration();
        Action register = () => _registrationClient.Register(registration);

        Exception? exception = Record.Exception(register);

        var outdated = exception as OutdatedClientException;
        Assert.Equal(MinimumVersion, outdated?.MinimumVersion);
    }

    [Fact]
    public void Register_UntypedFault_ThrowsServerErrorException()
    {
        _service.Register(default, default).ThrowsForAnyArgs(new FaultException());
        AccountRegistration registration = CreateRegistration();

        Action register = () => _registrationClient.Register(registration);

        Assert.Throws<ServerErrorException>(register);
    }

    [Fact]
    public void VerifyEmail_AnyCode_SendsEnteredCode()
    {
        _registrationClient.VerifyEmail(Email, EnteredCode);

        _service.Received(1).VerifyEmail(Arg.Any<string>(), EnteredCode, Arg.Any<ClientDevice>());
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

        _service.Received(1).VerifyEmail(Email, Arg.Any<string>(), Arg.Any<ClientDevice>());
    }

    [Fact]
    public void VerifyEmail_AnyCode_SendsTheClientDevice()
    {
        _registrationClient.VerifyEmail(Email, EnteredCode);

        _service.Received(1).VerifyEmail(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Is<ClientDevice>(device => IsExpectedDevice(device)));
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

        _service.Received(1).ResendVerificationCode(Email, Arg.Any<ClientDevice>());
    }

    [Fact]
    public void ResendVerificationCode_AnyIdentifier_SendsTheClientDevice()
    {
        _registrationClient.ResendVerificationCode(Email);

        _service.Received(1).ResendVerificationCode(
            Arg.Any<string>(),
            Arg.Is<ClientDevice>(device => IsExpectedDevice(device)));
    }

    [Fact]
    public void ResendVerificationCode_ServerSentCode_ReturnsSent()
    {
        _service.ResendVerificationCode(default, default).ReturnsForAnyArgs(ContractCodeDelivery.Sent);

        ClientCodeDelivery delivery = _registrationClient.ResendVerificationCode(Email);

        Assert.Equal(ClientCodeDelivery.Sent, delivery);
    }

    [Fact]
    public void ResendVerificationCode_ServerCouldNotSend_ReturnsNotSent()
    {
        _service.ResendVerificationCode(default, default).ReturnsForAnyArgs(ContractCodeDelivery.NotSent);

        ClientCodeDelivery delivery = _registrationClient.ResendVerificationCode(Email);

        Assert.Equal(ClientCodeDelivery.NotSent, delivery);
    }

    [Fact]
    public void ResendVerificationCode_ThrottledFault_ThrowsThreeMinuteRetryDelay()
    {
        var fault = new EmailVerificationResendThrottledFault { RetryAfterSeconds = RetryAfterSeconds };
        _service.ResendVerificationCode(default, default)
            .ThrowsForAnyArgs(new FaultException<EmailVerificationResendThrottledFault>(fault));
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

    private static bool IsExpectedDevice(ClientDevice device)
    {
        string fingerprint = DeviceIdentity.GetFingerprint();
        string clientVersion = DeviceIdentity.GetClientVersion();
        return device.DeviceFingerprint == fingerprint && device.ClientVersion == clientVersion;
    }
}
