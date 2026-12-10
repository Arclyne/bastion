using System;
using System.ServiceModel;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Accounts.Login;
using Bastion.Contracts.Accounts.Login;
using Bastion.Contracts.Accounts.TwoFactor;
using Xunit;

namespace Bastion.Client.Tests.Accounts;

public sealed class TestAccountContractTranslator
{
    private const int TwoAttemptsLeft = 2;
    private const int RetryAfterMinutes = 42;

    [Fact]
    public void ToServiceCallException_LoginCodeRejectedFault_KeepsTheRemainingAttempts()
    {
        var fault = new LoginCodeRejectedFault
        {
            Reason = LoginCodeRejectionReason.WrongCode,
            RemainingAttempts = TwoAttemptsLeft,
        };
        var failure = new FaultException<LoginCodeRejectedFault>(fault);

        Exception translated = AccountContractTranslator.ToServiceCallException(failure);

        var rejected = translated as LoginCodeRejectedException;
        Assert.Equal(TwoAttemptsLeft, rejected?.RemainingAttempts);
    }

    [Fact]
    public void ToServiceCallException_GuestEntryRejectedFault_KeepsTheMinutesToWait()
    {
        var fault = new GuestEntryRejectedFault { RetryAfterMinutes = RetryAfterMinutes };
        var failure = new FaultException<GuestEntryRejectedFault>(fault);

        Exception translated = AccountContractTranslator.ToServiceCallException(failure);

        var rejected = translated as GuestEntryRejectedException;
        Assert.Equal(RetryAfterMinutes, rejected?.RetryAfterMinutes);
    }

    private static FaultException<TwoFactorRejectedFault> CreateTwoFactorRejectedFault(TwoFactorRejectionReason reason)
    {
        var fault = new TwoFactorRejectedFault { Reason = reason };
        return new FaultException<TwoFactorRejectedFault>(fault);
    }

    private static FaultException<LoginCodeRejectedFault> CreateLoginCodeRejectedFault(LoginCodeRejectionReason reason)
    {
        var fault = new LoginCodeRejectedFault { Reason = reason };
        return new FaultException<LoginCodeRejectedFault>(fault);
    }
}
