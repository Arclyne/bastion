using System;
using Bastion.Domain.Auditing;
using Bastion.Server.Application.Registrations;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeAccountRegistrationService : IAccountRegistrationService
{
    private static readonly RegistrationForm _noForm = new()
    {
        Nickname = string.Empty,
        Email = string.Empty,
        Password = string.Empty,
        BirthDate = DateOnly.MinValue,
        PreferredLanguage = string.Empty,
        TermsVersion = string.Empty,
        TermsLanguage = string.Empty,
    };

    public VerificationCodeDelivery DeliveryAnswer { get; set; }

    public Exception? Failure { get; set; }

    public AccessAttempt ReceivedAttempt { get; private set; } = FakeConnections.NoAccessAttempt;

    public RegistrationForm ReceivedForm { get; private set; } = _noForm;

    public string ReceivedCode { get; private set; } = string.Empty;

    public VerificationCodeDelivery Register(AccessAttempt attempt, RegistrationForm form)
    {
        ReceivedAttempt = attempt;
        ReceivedForm = form;
        FakeFailure.ThrowIfSet(Failure);
        return DeliveryAnswer;
    }

    public void VerifyEmail(AccessAttempt attempt, string enteredCode)
    {
        ReceivedAttempt = attempt;
        ReceivedCode = enteredCode;
        FakeFailure.ThrowIfSet(Failure);
    }

    public VerificationCodeDelivery ResendVerificationCode(AccessAttempt attempt)
    {
        ReceivedAttempt = attempt;
        FakeFailure.ThrowIfSet(Failure);
        return DeliveryAnswer;
    }
}
