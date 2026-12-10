using System;

namespace Bastion.Client.Networking.Accounts.TwoFactor;

public sealed class TwoFactorRejectedException : Exception
{
    public TwoFactorRejectedException(TwoFactorRejection rejection, int remainingAttempts, Exception innerException)
        : base($"The second factor was not accepted. Rejection={rejection}", innerException)
    {
        ArgumentNullException.ThrowIfNull(innerException);

        Rejection = rejection;
        RemainingAttempts = remainingAttempts;
    }

    public TwoFactorRejection Rejection { get; }

    public int RemainingAttempts { get; }
}
