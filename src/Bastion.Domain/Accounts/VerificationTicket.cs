using System;

namespace Bastion.Domain.Accounts;

public sealed class VerificationTicket
{
    public VerificationTicket(byte[] codeHash, DateTime issuedAt, DateTime expiresAt)
    {
        ArgumentNullException.ThrowIfNull(codeHash);
        if (expiresAt <= issuedAt)
        {
            throw new ArgumentOutOfRangeException(nameof(expiresAt), expiresAt, "A code must expire after it is issued.");
        }

        CodeHash = codeHash;
        IssuedAt = issuedAt;
        ExpiresAt = expiresAt;
    }

    public byte[] CodeHash { get; }

    public DateTime IssuedAt { get; }

    public DateTime ExpiresAt { get; }
}
