using System;
using System.ServiceModel;
using Bastion.Client.Networking.Accounts;
using Bastion.Contracts.Accounts;
using Xunit;

namespace Bastion.Client.Tests.Accounts;

public sealed class TestAccountContractTranslator
{
    private const TwoFactorRejectionReason UnknownReason = (TwoFactorRejectionReason)99;
    private const LoginCodeRejectionReason UnknownLoginCodeReason = (LoginCodeRejectionReason)99;
    private const int TwoAttemptsLeft = 2;
    private const int RetryAfterMinutes = 42;

    [Theory]
    [InlineData(TwoFactorRejectionReason.WrongCode, TwoFactorRejection.WrongCode)]
    [InlineData(TwoFactorRejectionReason.AttemptsExhausted, TwoFactorRejection.AttemptsExhausted)]
    [InlineData(TwoFactorRejectionReason.CodeAlreadyUsed, TwoFactorRejection.CodeAlreadyUsed)]
    [InlineData(TwoFactorRejectionReason.WrongPassword, TwoFactorRejection.WrongPassword)]
    [InlineData(TwoFactorRejectionReason.AlreadyEnabled, TwoFactorRejection.AlreadyEnabled)]
    [InlineData(TwoFactorRejectionReason.AlreadyDisabled, TwoFactorRejection.AlreadyDisabled)]
    [InlineData(TwoFactorRejectionReason.GuestAccount, TwoFactorRejection.GuestAccount)]
    public void ToServiceCallException_TwoFactorRejectedFault_MapsRejection(
        TwoFactorRejectionReason reason,
        TwoFactorRejection expected)
    {
        FaultException<TwoFactorRejectedFault> failure = CreateTwoFactorRejectedFault(reason);

        Exception translated = AccountContractTranslator.ToServiceCallException(failure);

        var rejected = translated as TwoFactorRejectedException;
        Assert.Equal(expected, rejected?.Rejection);
    }

    [Fact]
    public void ToServiceCallException_UnknownTwoFactorReason_ThrowsArgumentOutOfRangeException()
    {
        FaultException<TwoFactorRejectedFault> failure = CreateTwoFactorRejectedFault(UnknownReason);

        Action translate = () => AccountContractTranslator.ToServiceCallException(failure);

        Assert.Throws<ArgumentOutOfRangeException>(translate);
    }

    [Theory]
    [InlineData(LoginCodeRejectionReason.WrongCode, LoginCodeRejection.WrongCode)]
    [InlineData(LoginCodeRejectionReason.AttemptsExhausted, LoginCodeRejection.AttemptsExhausted)]
    [InlineData(LoginCodeRejectionReason.CodeAlreadyUsed, LoginCodeRejection.CodeAlreadyUsed)]
    public void ToServiceCallException_LoginCodeRejectedFault_MapsRejection(
        LoginCodeRejectionReason reason,
        LoginCodeRejection expected)
    {
        FaultException<LoginCodeRejectedFault> failure = CreateLoginCodeRejectedFault(reason);

        Exception translated = AccountContractTranslator.ToServiceCallException(failure);

        var rejected = translated as LoginCodeRejectedException;
        Assert.Equal(expected, rejected?.Rejection);
    }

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
    public void ToServiceCallException_UnknownLoginCodeReason_ThrowsArgumentOutOfRangeException()
    {
        FaultException<LoginCodeRejectedFault> failure = CreateLoginCodeRejectedFault(UnknownLoginCodeReason);

        Action translate = () => AccountContractTranslator.ToServiceCallException(failure);

        Assert.Throws<ArgumentOutOfRangeException>(translate);
    }

    [Theory]
    [InlineData(RestrictionReason.Locked, AccountRestriction.Locked)]
    [InlineData(RestrictionReason.Pending, AccountRestriction.Pending)]
    [InlineData(RestrictionReason.Suspended, AccountRestriction.Suspended)]
    [InlineData(RestrictionReason.Banned, AccountRestriction.Banned)]
    [InlineData(RestrictionReason.TooManyAttempts, AccountRestriction.TooManyAttempts)]
    public void ToServiceCallException_AccountRestrictedFault_MapsRestriction(
        RestrictionReason reason,
        AccountRestriction expected)
    {
        var fault = new AccountRestrictedFault { Reason = reason };
        var failure = new FaultException<AccountRestrictedFault>(fault);

        Exception translated = AccountContractTranslator.ToServiceCallException(failure);

        var restricted = translated as AccountRestrictedException;
        Assert.Equal(expected, restricted?.Restriction);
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
