using System;

namespace Bastion.Server.Application.Security;

public sealed class HashedPassword
{
    public HashedPassword(byte[] hash, byte[] salt)
    {
        ArgumentNullException.ThrowIfNull(hash);
        ArgumentNullException.ThrowIfNull(salt);

        Hash = hash;
        Salt = salt;
    }

    public byte[] Hash { get; }

    public byte[] Salt { get; }
}
