using System;

namespace Bastion.Server.Application.Accounts;

public sealed class TwoFactorRejectedException : Exception
{
    private const int NoAttemptsLeft = 0;

    public TwoFactorRejectedException(TwoFactorRejection rejection)
        : this(rejection, NoAttemptsLeft)
    {
    }

    public TwoFactorRejectedException(TwoFactorRejection rejection, int remainingAttempts)
        : base($"The second factor was not accepted. Rejection={rejection}")
    {
        Rejection = rejection;
        RemainingAttempts = remainingAttempts;
    }

    public TwoFactorRejection Rejection { get; }

    public int RemainingAttempts { get; }
}
