using System;

namespace Bastion.Server.Application.Accounts.TwoFactor;

public sealed class TwoFactorRejectedException : Exception
{
    public TwoFactorRejectedException(TwoFactorRejection rejection)
        : base($"The second factor could not be changed. Rejection={rejection}")
    {
        Rejection = rejection;
    }

    public TwoFactorRejection Rejection { get; }
}
