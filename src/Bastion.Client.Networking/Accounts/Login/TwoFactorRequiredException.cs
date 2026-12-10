using System;

namespace Bastion.Client.Networking.Accounts.Login;

public sealed class TwoFactorRequiredException : Exception
{
    public TwoFactorRequiredException(PendingVerification pendingVerification, Exception innerException)
        : base("The account needs a code from its authenticator app to log in.", innerException)
    {
        ArgumentNullException.ThrowIfNull(pendingVerification);
        ArgumentNullException.ThrowIfNull(innerException);

        PendingVerification = pendingVerification;
    }

    public PendingVerification PendingVerification { get; }
}
