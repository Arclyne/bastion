using System;
using System.ServiceModel;
using Bastion.Client.Networking.Channels;
using Bastion.Contracts.Accounts;
using Bastion.Contracts.Accounts.TwoFactor;

namespace Bastion.Client.Networking.Accounts.TwoFactor;

public sealed class TwoFactorClient : ITwoFactorClient
{
    private readonly IServiceChannel<ITwoFactorService> _channel;

    public TwoFactorClient(IServiceChannel<ITwoFactorService> channel)
    {
        ArgumentNullException.ThrowIfNull(channel);

        _channel = channel;
    }

    public bool IsTwoFactorEnabled(string sessionToken)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        Func<ITwoFactorService, bool> isTwoFactorEnabled = service => service.IsTwoFactorEnabled(sessionToken);
        return Call(isTwoFactorEnabled);
    }

    public AuthenticatorSetup StartEnablingTwoFactor(string sessionToken, string password)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(password);

        Func<ITwoFactorService, TwoFactorSetup> startEnabling = service => service.StartEnablingTwoFactor(
            sessionToken,
            password);
        TwoFactorSetup setup = Call(startEnabling);
        return AccountContractTranslator.ToSetup(setup);
    }

    public void CompleteEnablingTwoFactor(
        string sessionToken,
        PendingVerification pendingVerification,
        string authenticatorCode)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(pendingVerification);
        ArgumentNullException.ThrowIfNull(authenticatorCode);

        AuthenticatorAnswer answer = AccountContractTranslator.ToAnswer(pendingVerification, authenticatorCode);
        Action<ITwoFactorService> completeEnabling = service => service.CompleteEnablingTwoFactor(sessionToken, answer);
        Call(completeEnabling);
    }

    public void AbandonEnablingTwoFactor(string sessionToken, PendingVerification pendingVerification)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(pendingVerification);

        string verificationToken = pendingVerification.VerificationToken;
        Action<ITwoFactorService> abandonEnabling = service => service.AbandonEnablingTwoFactor(
            sessionToken,
            verificationToken);
        Call(abandonEnabling);
    }

    public PendingVerification StartDisablingTwoFactor(string sessionToken, string password)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(password);

        Func<ITwoFactorService, IssuedVerification> startDisabling = service => service.StartDisablingTwoFactor(
            sessionToken,
            password);
        IssuedVerification verification = Call(startDisabling);
        return AccountContractTranslator.ToPendingVerification(verification);
    }

    public void CompleteDisablingTwoFactor(
        string sessionToken,
        PendingVerification pendingVerification,
        string authenticatorCode)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(pendingVerification);
        ArgumentNullException.ThrowIfNull(authenticatorCode);

        AuthenticatorAnswer answer = AccountContractTranslator.ToAnswer(pendingVerification, authenticatorCode);
        Action<ITwoFactorService> completeDisabling = service => service.CompleteDisablingTwoFactor(sessionToken, answer);
        Call(completeDisabling);
    }

    public void SendRemovalEmailCode(string sessionToken, PendingVerification pendingVerification)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(pendingVerification);

        string verificationToken = pendingVerification.VerificationToken;
        Action<ITwoFactorService> sendEmailCode = service => service.SendRemovalEmailCode(
            sessionToken,
            verificationToken);
        Call(sendEmailCode);
    }

    public void CompleteDisablingWithEmailCode(
        string sessionToken,
        PendingVerification pendingVerification,
        string emailCode)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(pendingVerification);
        ArgumentNullException.ThrowIfNull(emailCode);

        EmailCodeAnswer answer = AccountContractTranslator.ToEmailAnswer(pendingVerification, emailCode);
        Action<ITwoFactorService> completeDisabling = service => service.CompleteDisablingWithEmailCode(
            sessionToken,
            answer);
        Call(completeDisabling);
    }

    public void AbandonDisablingTwoFactor(string sessionToken, PendingVerification pendingVerification)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(pendingVerification);

        string verificationToken = pendingVerification.VerificationToken;
        Action<ITwoFactorService> abandonDisabling = service => service.AbandonDisablingTwoFactor(
            sessionToken,
            verificationToken);
        Call(abandonDisabling);
    }

    private TResult Call<TResult>(Func<ITwoFactorService, TResult> operation)
    {
        try
        {
            return _channel.Call(operation);
        }
        catch (CommunicationException ex)
        {
            throw AccountContractTranslator.ToServiceCallException(ex);
        }
        catch (TimeoutException ex)
        {
            throw AccountContractTranslator.ToServiceCallException(ex);
        }
    }

    private void Call(Action<ITwoFactorService> operation)
    {
        Func<ITwoFactorService, bool> completeOperation = service => CompleteOperation(operation, service);
        Call(completeOperation);
    }

    private static bool CompleteOperation(Action<ITwoFactorService> operation, ITwoFactorService service)
    {
        operation(service);
        return true;
    }
}
