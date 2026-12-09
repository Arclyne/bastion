using System;
using Bastion.Contracts.Accounts;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeTwoFactorService : ITwoFactorService
{
    public Exception? Failure { get; set; }

    public bool IsTwoFactorEnabled(string? sessionToken)
    {
        ThrowFailureIfSet();
        return false;
    }

    public TwoFactorSetup StartEnablingTwoFactor(string? sessionToken, string? password)
    {
        ThrowFailureIfSet();
        return new TwoFactorSetup();
    }

    public void CompleteEnablingTwoFactor(string? sessionToken, AuthenticatorAnswer? answer)
    {
        ThrowFailureIfSet();
    }

    public void AbandonEnablingTwoFactor(string? sessionToken, string? verificationToken)
    {
        ThrowFailureIfSet();
    }

    public IssuedVerification StartDisablingTwoFactor(string? sessionToken, string? password)
    {
        ThrowFailureIfSet();
        return new IssuedVerification();
    }

    public void CompleteDisablingTwoFactor(string? sessionToken, AuthenticatorAnswer? answer)
    {
        ThrowFailureIfSet();
    }

    public void AbandonDisablingTwoFactor(string? sessionToken, string? verificationToken)
    {
        ThrowFailureIfSet();
    }

    private void ThrowFailureIfSet()
    {
        if (Failure is not null)
        {
            throw Failure;
        }
    }
}
