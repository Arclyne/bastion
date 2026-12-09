using System;
using Bastion.Contracts.Accounts;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeTwoFactorService : ITwoFactorService
{
    public FakeTwoFactorService()
    {
        SetupAnswer = new TwoFactorSetup();
        VerificationAnswer = new IssuedVerification();
    }

    public bool IsEnabledAnswer { get; set; }

    public TwoFactorSetup SetupAnswer { get; set; }

    public IssuedVerification VerificationAnswer { get; set; }

    public Exception? Failure { get; set; }

    public string? ReceivedSessionToken { get; private set; }

    public string? ReceivedPassword { get; private set; }

    public AuthenticatorAnswer? ReceivedAnswer { get; private set; }

    public string? ReceivedVerificationToken { get; private set; }

    public bool IsTwoFactorEnabled(string? sessionToken)
    {
        Receive(sessionToken);
        return IsEnabledAnswer;
    }

    public TwoFactorSetup StartEnablingTwoFactor(string? sessionToken, string? password)
    {
        ReceivedPassword = password;
        Receive(sessionToken);
        return SetupAnswer;
    }

    public void CompleteEnablingTwoFactor(string? sessionToken, AuthenticatorAnswer? answer)
    {
        ReceivedAnswer = answer;
        Receive(sessionToken);
    }

    public void AbandonEnablingTwoFactor(string? sessionToken, string? verificationToken)
    {
        ReceivedVerificationToken = verificationToken;
        Receive(sessionToken);
    }

    public IssuedVerification StartDisablingTwoFactor(string? sessionToken, string? password)
    {
        ReceivedPassword = password;
        Receive(sessionToken);
        return VerificationAnswer;
    }

    public void CompleteDisablingTwoFactor(string? sessionToken, AuthenticatorAnswer? answer)
    {
        ReceivedAnswer = answer;
        Receive(sessionToken);
    }

    public void AbandonDisablingTwoFactor(string? sessionToken, string? verificationToken)
    {
        ReceivedVerificationToken = verificationToken;
        Receive(sessionToken);
    }

    private void Receive(string? sessionToken)
    {
        ReceivedSessionToken = sessionToken;
        FakeFailure.ThrowIfSet(Failure);
    }
}
