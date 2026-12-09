using System;
using Bastion.Server.Application.Accounts;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeTwoFactorSettingsService : ITwoFactorSettingsService
{
    private static readonly PendingVerification _noVerification = new(string.Empty, DateTime.MinValue);

    public bool IsEnabledAnswer { get; set; }

    public AuthenticatorSetup SetupAnswer { get; set; } = new(string.Empty, string.Empty, _noVerification);

    public PendingVerification PendingVerificationAnswer { get; set; } = _noVerification;

    public Exception? Failure { get; set; }

    public int CallCount { get; private set; }

    public string ReceivedSessionToken { get; private set; } = string.Empty;

    public DateTime ReceivedNow { get; private set; }

    public SessionAttempt ReceivedAttempt { get; private set; } = FakeConnections.NoSessionAttempt;

    public string ReceivedPassword { get; private set; } = string.Empty;

    public VerificationAnswer ReceivedAnswer { get; private set; } = new(string.Empty, string.Empty);

    public string ReceivedVerificationToken { get; private set; } = string.Empty;

    public bool IsTwoFactorEnabled(string sessionToken, DateTime now)
    {
        CallCount++;
        ReceivedSessionToken = sessionToken;
        ReceivedNow = now;
        FakeFailure.ThrowIfSet(Failure);
        return IsEnabledAnswer;
    }

    public AuthenticatorSetup StartEnablingTwoFactor(SessionAttempt attempt, string password)
    {
        RecordPasswordRequest(attempt, password);
        return SetupAnswer;
    }

    public void CompleteEnablingTwoFactor(SessionAttempt attempt, VerificationAnswer answer)
    {
        RecordAnswerRequest(attempt, answer);
    }

    public void AbandonEnablingTwoFactor(SessionAttempt attempt, string verificationToken)
    {
        RecordAbandonRequest(attempt, verificationToken);
    }

    public PendingVerification StartDisablingTwoFactor(SessionAttempt attempt, string password)
    {
        RecordPasswordRequest(attempt, password);
        return PendingVerificationAnswer;
    }

    public void CompleteDisablingTwoFactor(SessionAttempt attempt, VerificationAnswer answer)
    {
        RecordAnswerRequest(attempt, answer);
    }

    public void AbandonDisablingTwoFactor(SessionAttempt attempt, string verificationToken)
    {
        RecordAbandonRequest(attempt, verificationToken);
    }

    private void RecordPasswordRequest(SessionAttempt attempt, string password)
    {
        CallCount++;
        ReceivedAttempt = attempt;
        ReceivedPassword = password;
        FakeFailure.ThrowIfSet(Failure);
    }

    private void RecordAnswerRequest(SessionAttempt attempt, VerificationAnswer answer)
    {
        CallCount++;
        ReceivedAttempt = attempt;
        ReceivedAnswer = answer;
        FakeFailure.ThrowIfSet(Failure);
    }

    private void RecordAbandonRequest(SessionAttempt attempt, string verificationToken)
    {
        CallCount++;
        ReceivedAttempt = attempt;
        ReceivedVerificationToken = verificationToken;
        FakeFailure.ThrowIfSet(Failure);
    }
}
