using System;

namespace Bastion.Server.Application.Accounts.TwoFactor;

public sealed record PendingVerification
{
    public PendingVerification(string verificationToken, DateTime expiresAt)
    {
        ArgumentNullException.ThrowIfNull(verificationToken);

        VerificationToken = verificationToken;
        ExpiresAt = expiresAt;
    }

    public string VerificationToken { get; }

    public DateTime ExpiresAt { get; }
}
