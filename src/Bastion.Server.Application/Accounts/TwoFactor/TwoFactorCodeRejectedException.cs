using System;

namespace Bastion.Server.Application.Accounts.TwoFactor;

public sealed class TwoFactorCodeRejectedException : Exception
{
    private const int NoAttemptsLeft = 0;

    public TwoFactorCodeRejectedException(
        TwoFactorCodeRejection rejection,
        int remainingAttempts = NoAttemptsLeft)
        : base($"The code of the second factor was not accepted. Rejection={rejection}")
    {
        Rejection = rejection;
        RemainingAttempts = remainingAttempts;
    }

    public TwoFactorCodeRejection Rejection { get; }

    public int RemainingAttempts { get; }
}
