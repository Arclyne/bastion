using System;
using System.ServiceModel;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Contracts.Accounts.Login;
using Bastion.Contracts.Registrations;
using ContractCodeDelivery = Bastion.Contracts.Registrations.VerificationCodeDelivery;

namespace Bastion.Client.Networking.Registrations;

public sealed class RegistrationClient : IRegistrationClient
{
    private readonly IServiceChannel<IRegistrationService> _channel;

    public RegistrationClient(IServiceChannel<IRegistrationService> channel)
    {
        ArgumentNullException.ThrowIfNull(channel);

        _channel = channel;
    }

    public VerificationCodeDelivery Register(AccountRegistration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);

        RegistrationForm form = RegistrationContractTranslator.ToForm(registration);
        ClientDevice device = CreateClientDevice();
        Func<IRegistrationService, ContractCodeDelivery> register = service => service.Register(form, device);
        ContractCodeDelivery delivery = Call(register);
        return RegistrationContractTranslator.ToDelivery(delivery);
    }

    public NicknameCheck CheckNickname(string nickname)
    {
        ArgumentNullException.ThrowIfNull(nickname);

        Func<IRegistrationService, NicknameCheckResult> checkNickname = service => service.CheckNickname(nickname);
        NicknameCheckResult result = Call(checkNickname);
        return RegistrationContractTranslator.ToCheck(result);
    }

    public void VerifyEmail(string identifier, string code)
    {
        ArgumentNullException.ThrowIfNull(identifier);
        ArgumentNullException.ThrowIfNull(code);

        ClientDevice device = CreateClientDevice();
        Action<IRegistrationService> verifyEmail = service => service.VerifyEmail(identifier, code, device);
        Call(verifyEmail);
    }

    public VerificationCodeDelivery ResendVerificationCode(string identifier)
    {
        ArgumentNullException.ThrowIfNull(identifier);

        ClientDevice device = CreateClientDevice();
        Func<IRegistrationService, ContractCodeDelivery> resendCode = service => service.ResendVerificationCode(
            identifier,
            device);
        ContractCodeDelivery delivery = Call(resendCode);
        return RegistrationContractTranslator.ToDelivery(delivery);
    }

    private TResult Call<TResult>(Func<IRegistrationService, TResult> operation)
    {
        try
        {
            return _channel.Call(operation);
        }
        catch (CommunicationException ex)
        {
            throw ToServiceCallException(ex);
        }
        catch (TimeoutException ex)
        {
            throw ToServiceCallException(ex);
        }
    }

    private static Exception ToServiceCallException(Exception cause)
    {
        Exception translated = cause switch
        {
            FaultException<OutdatedClientFault> outdated => AccountContractTranslator.ToOutdatedClientException(outdated),
            FaultException<RegistrationRejectedFault> rejected => ToRegistrationRejectedException(rejected),
            FaultException<EmailVerificationRejectedFault> verificationRejected => ToEmailVerificationRejectedException(verificationRejected),
            FaultException<EmailVerificationResendThrottledFault> throttled => ToResendThrottledException(throttled),
            _ => ServiceFailureTranslator.ToServiceCallException(cause),
        };
        return translated;
    }

    private static RegistrationRejectedException ToRegistrationRejectedException(
        FaultException<RegistrationRejectedFault> fault)
    {
        RegistrationRejection rejection = RegistrationContractTranslator.ToRejection(fault.Detail);
        return new RegistrationRejectedException(rejection, fault);
    }

    private static EmailVerificationRejectedException ToEmailVerificationRejectedException(
        FaultException<EmailVerificationRejectedFault> fault)
    {
        var rejection = RegistrationContractTranslator.ToEmailVerificationRejection(fault.Detail.Reason);
        return new EmailVerificationRejectedException(rejection, fault);
    }

    private static EmailVerificationResendThrottledException ToResendThrottledException(
        FaultException<EmailVerificationResendThrottledFault> fault)
    {
        var retryDelay = TimeSpan.FromSeconds(fault.Detail.RetryAfterSeconds);
        return new EmailVerificationResendThrottledException(retryDelay, fault);
    }

    private void Call(Action<IRegistrationService> operation)
    {
        Func<IRegistrationService, bool> completeOperation = service => CompleteOperation(operation, service);
        Call(completeOperation);
    }

    private static bool CompleteOperation(Action<IRegistrationService> operation, IRegistrationService service)
    {
        operation(service);
        return true;
    }

    private static ClientDevice CreateClientDevice()
    {
        string fingerprint = DeviceIdentity.GetFingerprint();
        string clientVersion = DeviceIdentity.GetClientVersion();
        return new ClientDevice
        {
            DeviceFingerprint = fingerprint,
            ClientVersion = clientVersion,
        };
    }
}
