using System;

namespace Bastion.Server.Application.Accounts;

public sealed class TwoFactorRequiredException : Exception
{
    public TwoFactorRequiredException(PendingVerification pendingVerification)
        : base("The account needs a code from its authenticator app to log in.")
    {
        ArgumentNullException.ThrowIfNull(pendingVerification);

        PendingVerification = pendingVerification;
    }

    public PendingVerification PendingVerification { get; }
}
