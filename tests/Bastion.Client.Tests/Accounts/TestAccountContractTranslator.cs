using System;
using System.ServiceModel;
using Bastion.Client.Networking.Accounts;
using Bastion.Contracts.Accounts;
using Xunit;

namespace Bastion.Client.Tests.Accounts;

public sealed class TestAccountContractTranslator
{
    private const TwoFactorRejectionReason UnknownReason = (TwoFactorRejectionReason)99;
    private const int RetryAfterMinutes = 42;

    [Theory]
    [InlineData(TwoFactorRejectionReason.WrongCode, TwoFactorRejection.WrongCode)]
    [InlineData(TwoFactorRejectionReason.AttemptsExhausted, TwoFactorRejection.AttemptsExhausted)]
    [InlineData(TwoFactorRejectionReason.CodeAlreadyUsed, TwoFactorRejection.CodeAlreadyUsed)]
    [InlineData(TwoFactorRejectionReason.WrongPassword, TwoFactorRejection.WrongPassword)]
    [InlineData(TwoFactorRejectionReason.AlreadyEnabled, TwoFactorRejection.AlreadyEnabled)]
    [InlineData(TwoFactorRejectionReason.AlreadyDisabled, TwoFactorRejection.AlreadyDisabled)]
    [InlineData(TwoFactorRejectionReason.GuestAccount, TwoFactorRejection.GuestAccount)]
    public void ToClientException_TwoFactorRejectedFault_MapsRejection(
        TwoFactorRejectionReason reason,
        TwoFactorRejection expected)
    {
        FaultException<TwoFactorRejectedFault> failure = CreateTwoFactorRejectedFault(reason);

        Exception translated = AccountContractTranslator.ToClientException(failure);

        var rejected = translated as TwoFactorRejectedException;
        Assert.Equal(expected, rejected?.Rejection);
    }

    [Fact]
    public void ToClientException_UnknownTwoFactorReason_ThrowsArgumentOutOfRangeException()
    {
        FaultException<TwoFactorRejectedFault> failure = CreateTwoFactorRejectedFault(UnknownReason);

        Action translate = () => AccountContractTranslator.ToClientException(failure);

        Assert.Throws<ArgumentOutOfRangeException>(translate);
    }

    [Fact]
    public void ToClientException_GuestEntryRejectedFault_KeepsTheMinutesToWait()
    {
        var fault = new GuestEntryRejectedFault { RetryAfterMinutes = RetryAfterMinutes };
        var failure = new FaultException<GuestEntryRejectedFault>(fault);

        Exception translated = AccountContractTranslator.ToClientException(failure);

        var rejected = translated as GuestEntryRejectedException;
        Assert.Equal(RetryAfterMinutes, rejected?.RetryAfterMinutes);
    }

    private static FaultException<TwoFactorRejectedFault> CreateTwoFactorRejectedFault(TwoFactorRejectionReason reason)
    {
        var fault = new TwoFactorRejectedFault { Reason = reason };
        return new FaultException<TwoFactorRejectedFault>(fault);
    }
}
